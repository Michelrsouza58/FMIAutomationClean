using Android.Bluetooth;
using Android.Content;
using FMIAutomation.Services;
using Microsoft.Extensions.Logging;
using BluetoothDeviceModel = FMIAutomation.Models.BluetoothDevice;
using AndroidBluetoothDevice = Android.Bluetooth.BluetoothDevice;

namespace FMIAutomation.Platforms.Android.Services
{
    public class AndroidBluetoothPairingService : IBluetoothPairingService
    {
        private readonly ILogger<AndroidBluetoothPairingService> _logger;
        private BluetoothAdapter? _bluetoothAdapter;
        private PairingBroadcastReceiver? _pairingReceiver;
        
        public event EventHandler<PairingRequestEventArgs>? PairingRequested;
        public event EventHandler<PairingResultEventArgs>? PairingCompleted;

        public AndroidBluetoothPairingService(ILogger<AndroidBluetoothPairingService> logger)
        {
            _logger = logger;
            _bluetoothAdapter = BluetoothAdapter.DefaultAdapter;
            
            // Registrar receiver para eventos de pareamento
            RegisterPairingReceiver();
        }

        private void RegisterPairingReceiver()
        {
            try
            {
                _pairingReceiver = new PairingBroadcastReceiver(this);
                var filter = new IntentFilter();
                
                // Eventos de pareamento
                filter.AddAction(AndroidBluetoothDevice.ActionPairingRequest);
                filter.AddAction(AndroidBluetoothDevice.ActionBondStateChanged);
                filter.AddAction("android.bluetooth.device.action.PAIRING_CONFIRM");
                filter.AddAction("android.bluetooth.device.action.PAIRING_CANCEL");
                
                Platform.CurrentActivity?.RegisterReceiver(_pairingReceiver, filter);
                
                System.Diagnostics.Debug.WriteLine("[PAIRING] ✅ Pairing receiver registrado");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING] ❌ Erro ao registrar receiver: {ex.Message}");
            }
        }

        public async Task<bool> PairDeviceAsync(BluetoothDeviceModel device)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING] 🔗 Iniciando pareamento com: {device.Name} ({device.Address})");

                if (_bluetoothAdapter == null)
                {
                    System.Diagnostics.Debug.WriteLine("[PAIRING] ❌ Bluetooth adapter não disponível");
                    return false;
                }

                // Formatar endereço MAC corretamente para Android
                var formattedAddress = FormatBluetoothAddress(device.Address);
                System.Diagnostics.Debug.WriteLine($"[PAIRING] 📍 Endereço original: {device.Address}");
                System.Diagnostics.Debug.WriteLine($"[PAIRING] 📍 Endereço formatado: {formattedAddress}");

                // Verificar se já está pareado
                if (await IsDevicePairedAsync(formattedAddress))
                {
                    System.Diagnostics.Debug.WriteLine("[PAIRING] ✅ Dispositivo já pareado!");
                    return true;
                }

                // Obter dispositivo Bluetooth
                var bluetoothDevice = _bluetoothAdapter.GetRemoteDevice(formattedAddress);
                if (bluetoothDevice == null)
                {
                    System.Diagnostics.Debug.WriteLine("[PAIRING] ❌ Não foi possível obter dispositivo remoto");
                    return false;
                }

                System.Diagnostics.Debug.WriteLine($"[PAIRING] 📱 Dispositivo encontrado: {bluetoothDevice.Name ?? "Sem nome"}");
                System.Diagnostics.Debug.WriteLine($"[PAIRING] 🔗 Estado atual do bond: {bluetoothDevice.BondState}");

                // Tentar parear
                bool pairingResult = false;

                pairingResult = bluetoothDevice.CreateBond();

                if (pairingResult)
                {
                    System.Diagnostics.Debug.WriteLine("[PAIRING] 🔄 Solicitação de pareamento enviada, aguardando resposta...");
                    System.Diagnostics.Debug.WriteLine("[PAIRING] ⏰ IMPORTANTE: O ESP32 precisa aceitar o pareamento!");
                    System.Diagnostics.Debug.WriteLine("[PAIRING] 📱 Verificar se aparece notificação de pareamento no Android...");
                    
                    // Aguardar resultado do pareamento (timeout reduzido para 15 segundos)
                    var timeoutTask = Task.Delay(15000);
                    var pairingTask = WaitForPairingResult(formattedAddress);
                    
                    System.Diagnostics.Debug.WriteLine("[PAIRING] ⏳ Aguardando por 15 segundos...");
                    var completedTask = await Task.WhenAny(pairingTask, timeoutTask);
                    
                    if (completedTask == pairingTask)
                    {
                        var result = await pairingTask;
                        System.Diagnostics.Debug.WriteLine($"[PAIRING] {(result ? "✅" : "❌")} Pareamento {(result ? "bem-sucedido" : "falhou")}!");
                        
                        if (result)
                        {
                            System.Diagnostics.Debug.WriteLine("[PAIRING] ✅ ESP32 aceitou o pareamento! Dispositivos agora estão pareados.");
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine("[PAIRING] ❌ ESP32 rejeitou o pareamento ou houve erro.");
                        }
                        
                        return result;
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("[PAIRING] ⏰ TIMEOUT! ESP32 não respondeu em 15 segundos");
                        System.Diagnostics.Debug.WriteLine("[PAIRING] 💡 Possíveis causas:");
                        System.Diagnostics.Debug.WriteLine("[PAIRING] 💡 - ESP32 não está em modo pareamento");
                        System.Diagnostics.Debug.WriteLine("[PAIRING] 💡 - ESP32 não aceita pareamento Bluetooth clássico");
                        System.Diagnostics.Debug.WriteLine("[PAIRING] 💡 - Código do ESP32 não trata eventos de pareamento");
                        return false;
                    }
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[PAIRING] ❌ Falha ao iniciar pareamento");
                    return false;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING] ❌ Erro durante pareamento: {ex.Message}");
                _logger?.LogError(ex, "Erro durante pareamento do dispositivo {DeviceAddress}", device.Address);
                return false;
            }
        }

        private TaskCompletionSource<bool>? _pairingTaskSource;
        private string _currentPairingAddress = string.Empty;

        private Task<bool> WaitForPairingResult(string deviceAddress)
        {
            _currentPairingAddress = deviceAddress;
            _pairingTaskSource = new TaskCompletionSource<bool>();
            return _pairingTaskSource.Task;
        }

        public void OnPairingResult(string deviceAddress, bool success)
        {
            System.Diagnostics.Debug.WriteLine($"[PAIRING] 📨 Resultado do pareamento recebido: {deviceAddress} = {success}");
            
            if (_pairingTaskSource != null && _currentPairingAddress == deviceAddress)
            {
                _pairingTaskSource.SetResult(success);
                _pairingTaskSource = null;
                _currentPairingAddress = string.Empty;
            }

            PairingCompleted?.Invoke(this, new PairingResultEventArgs
            {
                DeviceAddress = deviceAddress,
                Success = success
            });
        }

        public void OnPairingRequest(AndroidBluetoothDevice device, string? passKey, PairingType pairingType)
        {
            System.Diagnostics.Debug.WriteLine($"[PAIRING] 🔐 Solicitação de pareamento: {device.Name} - Tipo: {pairingType} - PassKey: {passKey}");

            var args = new PairingRequestEventArgs
            {
                DeviceName = device.Name ?? "Dispositivo desconhecido",
                DeviceAddress = device.Address ?? string.Empty,
                PassKey = passKey,
                PairingType = pairingType
            };

            PairingRequested?.Invoke(this, args);
        }

        public async Task<bool> UnpairDeviceAsync(BluetoothDeviceModel device)
        {
            try
            {
                if (_bluetoothAdapter == null) return false;

                var formattedAddress = FormatBluetoothAddress(device.Address);
                var bluetoothDevice = _bluetoothAdapter.GetRemoteDevice(formattedAddress);
                if (bluetoothDevice?.BondState == Bond.Bonded)
                {
                    // Usar reflexão para acessar método removeBond (não público)
                    var method = bluetoothDevice.Class?.GetMethod("removeBond");
                    var result = method?.Invoke(bluetoothDevice, null);
                    
                    System.Diagnostics.Debug.WriteLine($"[PAIRING] 🔓 Despareamento: {result}");
                    return result != null && (bool)result;
                }

                return true; // Já não está pareado
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING] ❌ Erro ao desparear: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> IsDevicePairedAsync(string deviceAddress)
        {
            try
            {
                if (_bluetoothAdapter == null) return false;

                var formattedAddress = FormatBluetoothAddress(deviceAddress);
                var bluetoothDevice = _bluetoothAdapter.GetRemoteDevice(formattedAddress);
                var isPaired = bluetoothDevice?.BondState == Bond.Bonded;
                
                System.Diagnostics.Debug.WriteLine($"[PAIRING] 🔍 Status pareamento {deviceAddress}: {isPaired}");
                return isPaired;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING] ❌ Erro ao verificar pareamento: {ex.Message}");
                return false;
            }
        }

        private string FormatBluetoothAddress(string address)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING] 🔍 Formatando endereço BLE: {address}");
                
                // Remove todos os caracteres que não são hexadecimais
                var cleanAddress = System.Text.RegularExpressions.Regex.Replace(address, "[^0-9A-Fa-f]", "").ToUpper();
                System.Diagnostics.Debug.WriteLine($"[PAIRING] 🔍 Endereço limpo: {cleanAddress}");
                
                string macPart;
                
                if (cleanAddress.Length == 32)
                {
                    // UUID BLE format: extrair os últimos 12 caracteres (6 bytes MAC)
                    macPart = cleanAddress.Substring(20, 12); // Pega os últimos 6 bytes
                    System.Diagnostics.Debug.WriteLine($"[PAIRING] 🔍 Extraindo MAC do UUID BLE: {macPart}");
                }
                else if (cleanAddress.Length == 12)
                {
                    // Já é um MAC tradicional
                    macPart = cleanAddress;
                    System.Diagnostics.Debug.WriteLine($"[PAIRING] 🔍 MAC tradicional detectado: {macPart}");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"[PAIRING] ⚠️ Endereço com tamanho inesperado: {cleanAddress.Length} chars");
                    return address; // Retorna original se não conseguir formatar
                }
                
                // Formatar como XX:XX:XX:XX:XX:XX
                var formatted = string.Join(":", 
                    Enumerable.Range(0, 6)
                    .Select(i => macPart.Substring(i * 2, 2)));
                
                System.Diagnostics.Debug.WriteLine($"[PAIRING] ✅ MAC formatado: {address} → {formatted}");
                return formatted;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING] ❌ Erro ao formatar endereço {address}: {ex.Message}");
                return address; // Retorna original em caso de erro
            }
        }

        public void Dispose()
        {
            try
            {
                if (_pairingReceiver != null)
                {
                    Platform.CurrentActivity?.UnregisterReceiver(_pairingReceiver);
                    _pairingReceiver = null;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING] ❌ Erro ao limpar receiver: {ex.Message}");
            }
        }
    }

    // BroadcastReceiver para capturar eventos de pareamento
    public class PairingBroadcastReceiver : BroadcastReceiver
    {
        private readonly AndroidBluetoothPairingService _pairingService;

        public PairingBroadcastReceiver(AndroidBluetoothPairingService pairingService)
        {
            _pairingService = pairingService;
        }

        public override void OnReceive(Context? context, Intent? intent)
        {
            try
            {
                var action = intent?.Action;
                System.Diagnostics.Debug.WriteLine($"[PAIRING-RECEIVER] 📨 Evento recebido: {action}");

                if (action == null) return;

                var device = intent.GetParcelableExtra(AndroidBluetoothDevice.ExtraDevice) as AndroidBluetoothDevice;
                if (device == null) return;

                System.Diagnostics.Debug.WriteLine($"[PAIRING-RECEIVER] 📱 Dispositivo: {device.Name} ({device.Address})");

                switch (action)
                {
                    case AndroidBluetoothDevice.ActionPairingRequest:
                        HandlePairingRequest(intent, device);
                        break;
                        
                    case AndroidBluetoothDevice.ActionBondStateChanged:
                        HandleBondStateChanged(intent, device);
                        break;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-RECEIVER] ❌ Erro: {ex.Message}");
            }
        }

        private void HandlePairingRequest(Intent intent, AndroidBluetoothDevice device)
        {
            var pairingVariant = intent.GetIntExtra(AndroidBluetoothDevice.ExtraPairingVariant, -1);
            var passKey = intent.GetStringExtra(AndroidBluetoothDevice.ExtraPairingKey);
            
            System.Diagnostics.Debug.WriteLine($"[PAIRING-RECEIVER] 🔐 Tipo de pareamento: {pairingVariant}");
            System.Diagnostics.Debug.WriteLine($"[PAIRING-RECEIVER] 🔑 PassKey: {passKey}");

            var pairingType = pairingVariant switch
            {
                0 => PairingType.Numeric,  // PAIRING_VARIANT_PASSKEY_CONFIRMATION
                1 => PairingType.Pin,      // PAIRING_VARIANT_PASSKEY
                2 => PairingType.Consent,  // PAIRING_VARIANT_CONSENT  
                _ => PairingType.None
            };

            _pairingService.OnPairingRequest(device, passKey, pairingType);
        }

        private void HandleBondStateChanged(Intent intent, AndroidBluetoothDevice device)
        {
            var previousState = intent.GetIntExtra(AndroidBluetoothDevice.ExtraPreviousBondState, -1);
            var currentState = device.BondState;
            
            System.Diagnostics.Debug.WriteLine($"[PAIRING-RECEIVER] 🔄 Bond State: {previousState} → {currentState}");

            if (currentState == Bond.Bonded)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-RECEIVER] ✅ Dispositivo pareado com sucesso!");
                _pairingService.OnPairingResult(device.Address ?? string.Empty, true);
            }
            else if (currentState == Bond.None && (Bond)previousState == Bond.Bonding)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-RECEIVER] ❌ Pareamento falhou!");
                _pairingService.OnPairingResult(device.Address ?? string.Empty, false);
            }
        }
    }
}
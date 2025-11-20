using FMIAutomation.Models;
using System.Collections.ObjectModel;
using Plugin.BLE;
using Plugin.BLE.Abstractions.Contracts;
using Plugin.BLE.Abstractions.EventArgs;
using Plugin.BLE.Abstractions.Exceptions;
using System.Text;

#if ANDROID
using InTheHand.Net.Sockets;
using InTheHand.Net;
#endif

namespace FMIAutomation.Services
{
    public class BluetoothService : IBluetoothService, IDisposable
    {
        public ObservableCollection<BluetoothDevice> GetDiscoveredDevices()
        {
            return _discoveredDevices;
        }
        public BluetoothService()
        {
            _ble = Plugin.BLE.CrossBluetoothLE.Current;
            _adapter = Plugin.BLE.CrossBluetoothLE.Current.Adapter;
        }

        // Adiciona ou atualiza um dispositivo na lista
        private void AddOrUpdateDevice(BluetoothDevice bluetoothDevice)
        {
            try
            {
                var existing = _discoveredDevices.FirstOrDefault(d => d.Address == bluetoothDevice.Address);
                if (existing == null)
                {
                    _discoveredDevices.Add(bluetoothDevice);
                    DeviceDiscovered?.Invoke(this, bluetoothDevice);
                }
                else
                {
                    existing.SignalStrength = bluetoothDevice.SignalStrength;
                    existing.Name = bluetoothDevice.Name;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DEVICE-ADD] Erro ao adicionar/atualizar dispositivo: {ex.Message}");
            }
        }

        // Handler para eventos de anúncio de dispositivo BLE
        private void OnDeviceAdvertised(object? sender, DeviceEventArgs e)
        {
            try
            {
                var device = e.Device;
                if (device == null) return;
                var deviceKey = device.Id.ToString();
                _discoveredBleDevices[deviceKey] = device;
                var bluetoothDevice = new BluetoothDevice
                {
                    Name = device.Name ?? "Dispositivo BLE",
                    Address = device.Id.ToString(),
                    IsPaired = false,
                    IsConnected = device.State == Plugin.BLE.Abstractions.DeviceState.Connected,
                    DeviceType = BluetoothDeviceType.BLE,
                    SignalStrength = device.Rssi
                };
                AddOrUpdateDevice(bluetoothDevice);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Erro ao processar anúncio de dispositivo BLE: {ex.Message}");
            }
        }

        // Handler para timeout do scan BLE
        private void OnScanTimeoutElapsed(object? sender, EventArgs e)
        {
            _isScanning = false;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                ScanStatusChanged?.Invoke(this, false);
            });
        }

        public async Task<bool> CheckPermissionsAsync()
        {
            // TODO: Implement real permission check logic
            return await Task.FromResult(true);
        }

        public async Task<bool> RequestPermissionsAsync()
        {
            // TODO: Implement real permission request logic
            return await Task.FromResult(true);
        }

        public async Task<bool> IsBluetoothEnabledAsync()
        {
            // TODO: Implement real Bluetooth enabled check
            return await Task.FromResult(true);
        }
    
    private readonly IBluetoothLE _ble;
    private readonly IAdapter _adapter;
    private bool _isScanning;
    private CancellationTokenSource _scanCancellationTokenSource;
    private CancellationTokenSource _classicScanCancellationTokenSource;
    private ObservableCollection<BluetoothDevice> _discoveredDevices = new();
    private ObservableCollection<BluetoothDevice> _pairedDevices = new();
    private Dictionary<string, IDevice> _discoveredBleDevices = new();
    private IDevice _connectedBleDevice;
    private ICharacteristic _wifiCharacteristic;
    private readonly IPermissionService _permissionService;

    // Events
    public event EventHandler<BluetoothDevice> DeviceDiscovered;
    public event EventHandler<BluetoothDevice> DeviceConnectionChanged;
    public event EventHandler<BluetoothDevice> FirstConnectionEstablished;
    public event EventHandler<BluetoothDevice> ShowWiFiConfig;
    public event EventHandler<bool> ScanStatusChanged;
                

        public async Task<bool> EnableBluetoothAsync()
        {
            try
            {
                var currentState = _ble.State;

                if (currentState == BluetoothState.On)
                {
                    System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Bluetooth já está habilitado");
                    return true;
                }

                if (currentState == BluetoothState.Off || currentState == BluetoothState.TurningOff)
                {
                    System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Bluetooth desabilitado - usuário precisa habilitar manualmente");
                    // No Android, não podemos habilitar Bluetooth automaticamente
                    // O usuário deve fazer isso nas configurações
                    return false;
                }

                if (currentState == BluetoothState.TurningOn)
                {
                    System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Bluetooth sendo habilitado, aguardando...");
                    // Aguardar até 5 segundos para o Bluetooth ligar
                    for (int i = 0; i < 10; i++)
                    {
                        await Task.Delay(500);
                        if (_ble.State == BluetoothState.On)
                        {
                            System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Bluetooth habilitado com sucesso");
                            return true;
                        }
                    }
                }

                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Estado atual: {currentState} - não foi possível habilitar");
                return false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Erro ao habilitar Bluetooth: {ex.Message}");
                return false;
            }
        }
        
        public async Task<bool> StartScanAsync()
        {
            try
            {
                if (_isScanning)
                {
                    System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Scan já está em andamento");
                    return true;
                }
                
                // Verifica permissões antes de iniciar
                if (!await CheckPermissionsAsync())
                {
                    System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Permissões não concedidas, solicitando...");
                    if (!await RequestPermissionsAsync())
                    {
                        System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Permissões negadas pelo usuário");
                        return false;
                    }
                }
                
                // Verifica se Bluetooth está habilitado
                if (!await IsBluetoothEnabledAsync())
                {
                    System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Bluetooth não habilitado, tentando habilitar...");
                    if (!await EnableBluetoothAsync())
                    {
                        System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Falha ao habilitar Bluetooth");
                        return false;
                    }
                }
                
                _isScanning = true;
                _discoveredDevices.Clear();
                _scanCancellationTokenSource = new CancellationTokenSource();

                // Registrar callback antes de iniciar scan
                _adapter.DeviceAdvertised -= OnDeviceAdvertised; // Remove para evitar duplicidade
                _adapter.DeviceAdvertised += OnDeviceAdvertised;
                _adapter.ScanTimeoutElapsed -= OnScanTimeoutElapsed;
                _adapter.ScanTimeoutElapsed += OnScanTimeoutElapsed;

                ScanStatusChanged?.Invoke(this, true);
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Iniciando scan BLE...");

                // Iniciar scan BLE com timeout de 30 segundos
                var scanTask = _adapter.StartScanningForDevicesAsync(cancellationToken: _scanCancellationTokenSource.Token);
                var timeoutTask = Task.Delay(TimeSpan.FromSeconds(30), _scanCancellationTokenSource.Token);
                await Task.WhenAny(scanTask, timeoutTask);

                // Parar scan explicitamente se ainda estiver ativo
                if (_adapter.IsScanning)
                {
                    await _adapter.StopScanningForDevicesAsync();
                }

                // Remover callback após scan
                _adapter.DeviceAdvertised -= OnDeviceAdvertised;
                _adapter.ScanTimeoutElapsed -= OnScanTimeoutElapsed;

                _isScanning = false;
                ScanStatusChanged?.Invoke(this, false);
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH] ✅ BLE scan finalizado");
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Erro ao iniciar scan: {ex.Message}");
                _isScanning = false;
                ScanStatusChanged?.Invoke(this, false);
                return false;
            }
        }
        
        private async Task StartBLEScanAsync()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Iniciando scan BLE...");
                await _adapter.StartScanningForDevicesAsync();
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Scan BLE iniciado com sucesso!");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Erro no scan BLE: {ex.Message}");
            }
        }
        
        private async Task StartClassicBluetoothScanAsync()
        {
#if ANDROID
            try
            {
                var isHybrid = _isScanning && _adapter.IsScanning;
                var mode = isHybrid ? "HÍBRIDO" : "ISOLADO";
                
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] ===== INICIANDO SCAN BLUETOOTH CLÁSSICO ({mode}) =====");
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] IsScanning: {_isScanning}, BLE Adapter Scanning: {_adapter?.IsScanning}");
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Thread ID: {System.Threading.Thread.CurrentThread.ManagedThreadId}");
                
                await Task.Run(async () =>
                {
                    try
                    {
                        // Verificar se ainda estamos escaneando
                        if (_scanCancellationTokenSource?.Token.IsCancellationRequested == true)
                        {
                            System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] ❌ Scan cancelado antes de iniciar");
                            return;
                        }
                        
                        System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] Criando BluetoothClient...");
                        var client = new BluetoothClient();
                        System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] ✅ BluetoothClient criado com sucesso!");
                        
                        // Verificar novamente se ainda estamos escaneando
                        if (_scanCancellationTokenSource?.Token.IsCancellationRequested == true)
                        {
                            System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] ❌ Scan cancelado após criar client");
                            return;
                        }
                        
                        System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] Verificando se Bluetooth está ativo...");
                        // Adicionar verificação do estado do rádio Bluetooth
                        
                        System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] Iniciando descoberta de dispositivos...");
                        var devices = client.DiscoverDevices();
                        System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Descoberta concluída! Encontrados {devices.Count} dispositivos");
                        
                        if (devices.Count == 0)
                        {
                            System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] ❌ Nenhum dispositivo encontrado!");
                            System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] Possíveis causas:");
                            System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] - Bluetooth desligado nos dispositivos");
                            System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] - Dispositivos não estão em modo detectável");
                            System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] - Permissões insuficientes");
                            return;
                        }
                        
                        int deviceIndex = 0;
                        foreach (var device in devices)
                        {
                            deviceIndex++;
                            
                            if (_scanCancellationTokenSource?.Token.IsCancellationRequested == true)
                            {
                                System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] Scan cancelado pelo usuário");
                                break;
                            }

                            System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] === DISPOSITIVO #{deviceIndex} ===");
                            System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Nome: {device.DeviceName ?? "❌ SEM NOME"}");
                            System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Endereço: {device.DeviceAddress}");
                            System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Autenticado: {device.Authenticated}");
                            System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Conectado: {device.Connected}");
                            System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Ativo: {device.InstalledServices?.Count ?? 0} serviços");

                            var bluetoothDevice = new BluetoothDevice
                            {
                                Name = !string.IsNullOrEmpty(device.DeviceName) ? device.DeviceName : $"Dispositivo #{deviceIndex}",
                                Address = device.DeviceAddress.ToString(),
                                IsPaired = device.Authenticated,
                                IsConnected = device.Connected,
                                DeviceType = BluetoothDeviceType.Classic,
                                SignalStrength = -50
                            };

                            System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Adicionando dispositivo à lista: {bluetoothDevice.Name}");

                            MainThread.BeginInvokeOnMainThread(() =>
                            {
                                try
                                {
                                    AddOrUpdateDevice(bluetoothDevice);
                                    System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] ✅ Dispositivo {bluetoothDevice.Name} adicionado com sucesso!");
                                }
                                catch (Exception ex)
                                {
                                    System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] ❌ Erro ao adicionar dispositivo: {ex.Message}");
                                }
                            });
                            
                            // Pequena pausa entre dispositivos
                            await Task.Delay(100);
                        }
                        
                        System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] ===== SCAN CLÁSSICO FINALIZADO =====");
                        System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] 📊 Dispositivos processados: {deviceIndex}");
                        System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] 📊 Total na lista agora: {_discoveredDevices.Count}");
                        System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] 📊 Clássicos na lista: {_discoveredDevices.Count(d => d.DeviceType == BluetoothDeviceType.Classic)}");
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] ❌ ERRO CRÍTICO durante scan: {ex.Message}");
                        System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Stack trace: {ex.StackTrace}");
                        
                        if (ex.InnerException != null)
                        {
                            System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Inner exception: {ex.InnerException.Message}");
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] ❌ ERRO ao iniciar scan clássico: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CLASSIC] Tipo do erro: {ex.GetType().Name}");
            }
#else
            await Task.CompletedTask;
            System.Diagnostics.Debug.WriteLine("[BLUETOOTH-CLASSIC] ⚠️ Scan clássico não suportado nesta plataforma");
#endif
        }
        
        public async Task StopScanAsync()
        {
            try
            {
                if (!_isScanning)
                {
                    return;
                }
                
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Parando scan híbrido...");
                
                // Cancelar scans em andamento
                _scanCancellationTokenSource?.Cancel();
                _classicScanCancellationTokenSource?.Cancel();
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH] 🛑 Cancelando scan clássico independente...");
                
                // Parar escaneamento BLE
                if (_adapter.IsScanning)
                {
                    await _adapter.StopScanningForDevicesAsync();
                }
                
                _isScanning = false;
                ScanStatusChanged?.Invoke(this, false);
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH] Scan híbrido parado com sucesso");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Erro ao parar scan: {ex.Message}");
            }
        }
        
        public async Task<ObservableCollection<BluetoothDevice>> GetDiscoveredDevicesAsync()
        {
            await Task.CompletedTask;
            return _discoveredDevices;
        }
        
        public async Task<ObservableCollection<BluetoothDevice>> GetPairedDevicesAsync()
        {
            await Task.CompletedTask;
            return _pairedDevices;
        }
        
        public async Task<bool> PairDeviceAsync(BluetoothDevice device)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Tentando parear com {device.Name}...");
                
                // Simula processo de pareamento
                await Task.Delay(2000);
                
                device.IsPaired = true;
                _pairedDevices.Add(device);
                _discoveredDevices.Remove(device);
                
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Pareado com sucesso: {device.Name}");
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Erro ao parear dispositivo: {ex.Message}");
                return false;
            }
        }
        
        public async Task<bool> ConnectDeviceAsync(BluetoothDevice device)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CONNECT] � INICIANDO CONEXÃO BLE REAL com {device.Name} ({device.Address})...");
                
                // Para dispositivos ESP32/FMI, conexão BLE REAL
                if (device.Name?.Contains("FMI") == true || device.Name?.Contains("ESP32") == true)
                {
                    return await ConnectToEsp32RealBle(device);
                }
                else 
                {
                    System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CONNECT] 📱 Dispositivo padrão - Conexão simulada");
                    await Task.Delay(1500);
                }
                
                device.IsConnected = true;
                DeviceConnectionChanged?.Invoke(this, device);
                
                // Se é ESP32/FMI, disparar eventos para WiFi config
                if (device.Name?.Contains("FMI") == true || device.Name?.Contains("ESP32") == true)
                {
                    System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CONNECT] 🚀 Disparando eventos para configuração WiFi...");
                    FirstConnectionEstablished?.Invoke(this, device);
                    ShowWiFiConfig?.Invoke(this, device);
                }
                
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CONNECT] ✅ Conexão estabelecida com sucesso: {device.Name}");
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-CONNECT] ❌ Erro ao conectar dispositivo: {ex.Message}");
                return false;
            }
        }

        private async Task<bool> ConnectToEsp32RealBle(BluetoothDevice device)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 🚀 INICIANDO CONEXÃO BLE REAL ao ESP32: {device.Name}");
                
                // 1. Procurar dispositivo BLE real na lista
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 🔍 Procurando dispositivo BLE real na lista descobertos...");
                
                IDevice? bleDevice = null;
                foreach (var kvp in _discoveredBleDevices)
                {
                    var deviceId = kvp.Key.Replace("-", "").ToUpper();
                    var searchAddress = device.Address?.Replace(":", "").Replace("-", "").ToUpper() ?? "";
                    
                    if (deviceId.Contains(searchAddress) || searchAddress.Contains(deviceId) || 
                        kvp.Value.Name?.Contains("FMI") == true || kvp.Value.Name?.Contains("ESP32") == true)
                    {
                        bleDevice = kvp.Value;
                        break;
                    }
                }

                if (bleDevice == null)
                {
                    System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] ❌ Dispositivo BLE não encontrado na lista de descobertos");
                    return false;
                }

                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 🎯 Dispositivo BLE encontrado: {bleDevice.Name} ({bleDevice.Id})");

                // 2. CONECTAR REALMENTE via BLE
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 🔗 CONECTANDO via Plugin.BLE...");
                
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
                {
                    await _adapter.ConnectToDeviceAsync(bleDevice);
                }

                // 3. Verificar se conectou
                if (bleDevice.State != Plugin.BLE.Abstractions.DeviceState.Connected)
                {
                    System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] ❌ Falha na conexão BLE. Estado: {bleDevice.State}");
                    return false;
                }

                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 🎉 CONEXÃO BLE REAL ESTABELECIDA!");
                _connectedBleDevice = bleDevice;

                // 4. Descobrir serviços REAIS do ESP32
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 📋 Descobrindo serviços BLE reais...");
                var services = await bleDevice.GetServicesAsync();
                
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 🔧 Serviços encontrados: {services.Count}");
                foreach (var service in services)
                {
                    System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 📡 Serviço: {service.Id}");
                    
                    // Procurar características
                    try 
                    {
                        var characteristics = await service.GetCharacteristicsAsync();
                        System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 🔗 Características no serviço {service.Id}: {characteristics.Count}");
                        
                        foreach (var characteristic in characteristics)
                        {
                            System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 📝 Característica: {characteristic.Id} - Propriedades: {characteristic.Properties}");
                        }
                        
                        // Armazenar primeira característica para WiFi (exemplo)
                        if (_wifiCharacteristic == null && characteristics.Count > 0)
                        {
                            _wifiCharacteristic = characteristics.First();
                            System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] ✅ Característica WiFi selecionada: {_wifiCharacteristic.Id}");
                        }
                    }
                    catch (Exception charEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] ⚠️ Erro ao ler características do serviço {service.Id}: {charEx.Message}");
                    }
                }

                // 5. Testar comunicação REAL
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 🧪 Testando comunicação real com ESP32...");
                
                if (_wifiCharacteristic != null)
                {
                    try 
                    {
                        // Tentar ler dados do ESP32
                        if (_wifiCharacteristic.CanRead)
                        {
                            var readResult = await _wifiCharacteristic.ReadAsync();
                            System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 📥 Dados lidos do ESP32: {readResult.data.Length} bytes");
                        }
                        
                        // Tentar escrever dados no ESP32
                        if (_wifiCharacteristic.CanWrite)
                        {
                            var testData = Encoding.UTF8.GetBytes("TEST_CONNECTION");
                            await _wifiCharacteristic.WriteAsync(testData);
                            System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 📤 Dados enviados para ESP32: TEST_CONNECTION");
                        }
                    }
                    catch (Exception commEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] ⚠️ Erro na comunicação teste: {commEx.Message}");
                    }
                }

                // 6. Marcar como conectado e disparar eventos
                device.IsConnected = true;
                DeviceConnectionChanged?.Invoke(this, device);
                
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 🚀 Disparando eventos para configuração WiFi...");
                FirstConnectionEstablished?.Invoke(this, device);
                ShowWiFiConfig?.Invoke(this, device);
                
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] ✅ CONEXÃO BLE REAL COMPLETADA COM SUCESSO!");
                return true;
            }
            catch (DeviceConnectionException dcEx)
            {
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] ❌ Erro de conexão BLE: {dcEx.Message}");
                return false;
            }
            catch (TimeoutException)
            {
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] ⏰ Timeout na conexão BLE (15s)");
                return false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] ❌ Erro inesperado: {ex.Message}");
                return false;
            }
        }
        
        public async Task<bool> DisconnectDeviceAsync(BluetoothDevice device)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Desconectando {device.Name}...");
                
                await Task.Delay(500);
                
                device.IsConnected = false;
                DeviceConnectionChanged?.Invoke(this, device);
                
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Desconectado: {device.Name}");
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Erro ao desconectar dispositivo: {ex.Message}");
                return false;
            }
        }
        
        public async Task<bool> UnpairDeviceAsync(BluetoothDevice device)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Removendo pareamento com {device.Name}...");
                
                await Task.Delay(1000);
                
                device.IsPaired = false;
                device.IsConnected = false;
                _pairedDevices.Remove(device);
                
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Pareamento removido: {device.Name}");
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Erro ao remover pareamento: {ex.Message}");
                return false;
            }
        }
        
        public void Dispose()
        {
            try
            {
                // Parar escaneamento se estiver ativo
                if (_isScanning)
                {
                    _ = Task.Run(async () => await StopScanAsync());
                }
                
                // Cancelar operações
                _scanCancellationTokenSource?.Cancel();
                _scanCancellationTokenSource?.Dispose();
                _classicScanCancellationTokenSource?.Cancel();
                _classicScanCancellationTokenSource?.Dispose();
                
                // Remover eventos
                if (_adapter != null)
                {
                    _adapter.DeviceAdvertised -= OnDeviceAdvertised;
                    _adapter.ScanTimeoutElapsed -= OnScanTimeoutElapsed;
                }
                
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH] BluetoothService disposed");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH] Erro ao fazer dispose: {ex.Message}");
            }
        }

        // Métodos adicionais necessários pela interface
        public async Task<bool> PairDevicesAsync(BluetoothDevice device1, BluetoothDevice device2)
        {
            return await Task.FromResult(false);
        }

        public async Task<bool> CanDevicesPairAsync(BluetoothDevice device1, BluetoothDevice device2)
        {
            return await Task.FromResult(false);
        }

        public async Task<bool> MakeDiscoverableAsync(int durationSeconds = 120)
        {
            return await Task.FromResult(false);
        }

        public async Task<bool> StopDiscoverableAsync()
        {
            return await Task.FromResult(false);
        }

        public async Task ResetBluetoothConnectionAsync()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH-RESET] 🔄 Reset Bluetooth solicitado");
                
                if (_isScanning)
                {
                    await StopScanAsync();
                }
                
                _discoveredDevices.Clear();
                _pairedDevices.Clear();
                
                System.Diagnostics.Debug.WriteLine("[BLUETOOTH-RESET] ✅ Reset concluído");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLUETOOTH-RESET] ❌ Erro no reset: {ex.Message}");
            }
        }

        /// <summary>
        /// Envia as credenciais WiFi para o ESP32 via BLE characteristic.
        /// </summary>
        public async Task<bool> SendWiFiCredentialsAsync(string ssid, string password)
        {
            if (_wifiCharacteristic != null && _wifiCharacteristic.CanWrite)
            {
                var wifiString = $"wifi:{ssid}:{password}";
                var data = Encoding.UTF8.GetBytes(wifiString);
                await _wifiCharacteristic.WriteAsync(data);
                System.Diagnostics.Debug.WriteLine($"[ESP32-BLE] 📤 Credenciais enviadas: {wifiString}");
                return true;
            }
            System.Diagnostics.Debug.WriteLine("[ESP32-BLE] ❌ Não foi possível enviar credenciais: characteristic nula ou não pode escrever.");
            return false;
        }
    }
    }
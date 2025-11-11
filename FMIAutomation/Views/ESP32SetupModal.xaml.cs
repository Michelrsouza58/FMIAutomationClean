using FMIAutomation.Services;
using FMIAutomation.Models;
using Microsoft.Maui.Controls;

namespace FMIAutomation.Views
{
    public partial class ESP32SetupModal : ContentPage
    {
        private readonly IDeviceStorageService _deviceStorage;
        private readonly BluetoothDevice _connectedDevice;
        private bool _isFirstConnection;

        public ESP32SetupModal(IDeviceStorageService deviceStorage, BluetoothDevice connectedDevice, bool isFirstConnection = true)
        {
            InitializeComponent();
            _deviceStorage = deviceStorage;
            _connectedDevice = connectedDevice;
            _isFirstConnection = isFirstConnection;
            
            SetupModal();
        }

        private void SetupModal()
        {
            DeviceNameLabel.Text = _connectedDevice.Name;
            
            // Sugerir nome personalizado baseado no nome do dispositivo
            if (!string.IsNullOrEmpty(_connectedDevice.Name))
            {
                var suggestedName = GenerateSuggestedName(_connectedDevice.Name);
                CustomNameEntry.Placeholder = $"Ex: {suggestedName}";
            }

            // Se não é primeira conexão, ajustar interface
            if (!_isFirstConnection)
            {
                Title = "Configurações do ESP32";
                // Pode carregar configurações existentes aqui
            }
        }

        private string GenerateSuggestedName(string deviceName)
        {
            var suggestions = new[]
            {
                "ESP32 Sala de Estar",
                "ESP32 Quarto Principal", 
                "ESP32 Cozinha",
                "ESP32 Escritório",
                "ESP32 Garagem"
            };

            var random = new Random();
            return suggestions[random.Next(suggestions.Length)];
        }

        private async void OnConfigureWiFiClicked(object sender, EventArgs e)
        {
            await SaveCurrentSettings();
            
            // Navegar para página de configuração WiFi
            var wifiPage = new ESP32WiFiConfigPage(
                Handler?.MauiContext?.Services.GetService<IBluetoothService>()!, 
                _connectedDevice);
            
            await Navigation.PushModalAsync(wifiPage);
            
            // Fechar este modal após navegar
            await CloseModal();
        }

        private async void OnSkipToControlClicked(object sender, EventArgs e)
        {
            await SaveCurrentSettings();
            
            // Navegar para página de controle do dispositivo
            await Shell.Current.GoToAsync($"devicecontrol?deviceId={_connectedDevice.Address}");
            
            await CloseModal();
        }

        private async void OnSaveAndCloseClicked(object sender, EventArgs e)
        {
            await SaveCurrentSettings();
            await CloseModal();
        }

        private async Task SaveCurrentSettings()
        {
            try
            {
                // Verificar se o dispositivo já está salvo
                var existingDevice = await _deviceStorage.GetDeviceByAddressAsync(_connectedDevice.Address);
                
                PairedDevice deviceToSave;
                
                if (existingDevice != null)
                {
                    // Atualizar dispositivo existente
                    deviceToSave = existingDevice;
                }
                else
                {
                    // Criar novo dispositivo pareado
                    deviceToSave = new PairedDevice
                    {
                        Name = _connectedDevice.Name,
                        Address = _connectedDevice.Address,
                        DeviceType = _connectedDevice.DeviceType.ToString(),
                        FirstPaired = DateTime.Now,
                        AdditionalInfo = new Dictionary<string, string>
                        {
                            { "SignalStrength", _connectedDevice.SignalStrength.ToString() },
                            { "Platform", "BLE" },
                            { "SetupCompleted", "true" }
                        }
                    };
                }

                // Aplicar configurações do modal
                if (!string.IsNullOrWhiteSpace(CustomNameEntry.Text))
                {
                    deviceToSave.CustomName = CustomNameEntry.Text.Trim();
                }

                deviceToSave.AutoConnect = AutoConnectSwitch.IsToggled;
                deviceToSave.LastConnected = DateTime.Now;

                // Salvar configurações adicionais
                deviceToSave.AdditionalInfo["NotificationsEnabled"] = NotificationsSwitch.IsToggled.ToString();
                deviceToSave.AdditionalInfo["SetupModalShown"] = DateTime.Now.ToString();
                
                if (_isFirstConnection)
                {
                    deviceToSave.AdditionalInfo["FirstSetupCompleted"] = DateTime.Now.ToString();
                }

                await _deviceStorage.SavePairedDeviceAsync(deviceToSave);

                System.Diagnostics.Debug.WriteLine($"[ESP32-SETUP] ✅ Configurações salvas para {_connectedDevice.Name}");
                System.Diagnostics.Debug.WriteLine($"[ESP32-SETUP] Nome personalizado: {deviceToSave.CustomName ?? "N/A"}");
                System.Diagnostics.Debug.WriteLine($"[ESP32-SETUP] Auto-connect: {deviceToSave.AutoConnect}");
                System.Diagnostics.Debug.WriteLine($"[ESP32-SETUP] Notificações: {NotificationsSwitch.IsToggled}");

                // Mostrar confirmação
                if (_isFirstConnection)
                {
                    await DisplayAlert("✅ Configuração Salva", 
                        $"O ESP32 '{deviceToSave.CustomName ?? deviceToSave.Name}' foi configurado com sucesso!", 
                        "OK");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ESP32-SETUP] ❌ Erro ao salvar configurações: {ex.Message}");
                await DisplayAlert("❌ Erro", 
                    $"Erro ao salvar configurações: {ex.Message}", 
                    "OK");
            }
        }

        private async Task CloseModal()
        {
            try
            {
                await Navigation.PopModalAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ESP32-SETUP] Erro ao fechar modal: {ex.Message}");
                // Como fallback, tentar voltar via Shell
                await Shell.Current.GoToAsync("..");
            }
        }

        protected override bool OnBackButtonPressed()
        {
            // Interceptar botão de voltar para garantir que as configurações sejam salvas
            Device.BeginInvokeOnMainThread(async () =>
            {
                var result = await DisplayAlert("💾 Salvar Configurações?", 
                    "Deseja salvar as configurações antes de sair?", 
                    "Sim", "Não");
                
                if (result)
                {
                    await SaveCurrentSettings();
                }
                
                await CloseModal();
            });
            
            return true; // Impedir o comportamento padrão
        }
    }
}
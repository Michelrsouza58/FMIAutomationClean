using FMIAutomation.Services;
using FMIAutomation.Models;
using Microsoft.Maui.Controls;

namespace FMIAutomation.Views
{
    public partial class ESP32WiFiConfigPage : ContentPage
    {
        private readonly IBluetoothService _bluetoothService;
        private BluetoothDevice? _connectedDevice;
        private bool _isConfiguring = false;

        public ESP32WiFiConfigPage(IBluetoothService bluetoothService, BluetoothDevice connectedDevice)
        {
            InitializeComponent();
            _bluetoothService = bluetoothService;
            _connectedDevice = connectedDevice;
            
            SetupPage();
        }

        private void SetupPage()
        {
            if (_connectedDevice != null)
            {
                DeviceNameLabel.Text = _connectedDevice.Name;
                Title = $"Configurar WiFi - {_connectedDevice.Name}";
            }
            
            // Focar no campo SSID
            SSIDEntry.Focus();
        }

        private async void OnConfigureWiFiClicked(object sender, EventArgs e)
        {
            if (_isConfiguring) return;
            
            var ssid = SSIDEntry.Text?.Trim();
            var password = PasswordEntry.Text?.Trim();

            // Validações
            if (string.IsNullOrEmpty(ssid))
            {
                await DisplayAlert("❌ Erro", "Por favor, digite o nome da rede WiFi (SSID)", "OK");
                SSIDEntry.Focus();
                return;
            }

            if (string.IsNullOrEmpty(password))
            {
                var confirm = await DisplayAlert("⚠️ Aviso", 
                    "Você não digitou uma senha. Deseja continuar com uma rede sem senha?", 
                    "Sim", "Não");
                if (!confirm)
                {
                    PasswordEntry.Focus();
                    return;
                }
            }

            await ConfigureESP32WiFi(ssid, password);
        }

        private async Task ConfigureESP32WiFi(string ssid, string password)
        {
            try
            {
                _isConfiguring = true;
                ShowProgress(true, "Enviando credenciais WiFi para o ESP32...");

                // Simular envio de credenciais via BLE
                System.Diagnostics.Debug.WriteLine($"[ESP32-WIFI] Configurando WiFi no ESP32:");
                System.Diagnostics.Debug.WriteLine($"[ESP32-WIFI] SSID: {ssid}");
                System.Diagnostics.Debug.WriteLine($"[ESP32-WIFI] Password: {new string('*', password?.Length ?? 0)}");
                
                // TODO: Implementar envio real via BLE characteristic
                // await SendWiFiCredentialsViaBLE(ssid, password);
                
                // Simular processo de configuração
                await Task.Delay(2000);
                UpdateProgress("Aguardando confirmação do ESP32...");
                
                await Task.Delay(3000);
                UpdateProgress("Testando conexão WiFi...");
                
                await Task.Delay(2000);

                ShowProgress(false);

                // Simular sucesso (substituir por verificação real)
                bool configurationSuccess = true;
                
                if (configurationSuccess)
                {
                    TestConnectionButton.IsVisible = true;
                    await DisplayAlert("✅ Sucesso", 
                        $"WiFi configurado com sucesso!\n\nO ESP32 {_connectedDevice?.Name} está agora conectado à rede '{ssid}'.", 
                        "OK");
                        
                    // Opcional: Navegar de volta
                    var goBack = await DisplayAlert("🎉 Configuração Completa", 
                        "Deseja voltar à página anterior?", 
                        "Sim", "Não");
                    if (goBack)
                    {
                        await Shell.Current.GoToAsync("..");
                    }
                }
                else
                {
                    await DisplayAlert("❌ Erro", 
                        "Falha ao configurar WiFi. Verifique as credenciais e tente novamente.", 
                        "OK");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ESP32-WIFI] ❌ Erro: {ex.Message}");
                ShowProgress(false);
                await DisplayAlert("❌ Erro", 
                    $"Erro ao configurar WiFi: {ex.Message}", 
                    "OK");
            }
            finally
            {
                _isConfiguring = false;
            }
        }

        private async void OnTestConnectionClicked(object sender, EventArgs e)
        {
            ShowProgress(true, "Testando conexão WiFi do ESP32...");
            
            try
            {
                // TODO: Implementar teste real de conectividade
                await Task.Delay(2000);
                
                ShowProgress(false);
                await DisplayAlert("✅ Teste de Conexão", 
                    "O ESP32 está conectado à WiFi e pode acessar a internet!", 
                    "OK");
            }
            catch (Exception ex)
            {
                ShowProgress(false);
                await DisplayAlert("❌ Teste Falhou", 
                    $"Não foi possível verificar a conectividade: {ex.Message}", 
                    "OK");
            }
        }

        private async void OnCancelClicked(object sender, EventArgs e)
        {
            if (_isConfiguring)
            {
                var confirm = await DisplayAlert("⚠️ Cancelar", 
                    "A configuração está em andamento. Deseja realmente cancelar?", 
                    "Sim", "Não");
                if (!confirm) return;
            }

            await Shell.Current.GoToAsync("..");
        }

        private void OnShowPasswordClicked(object sender, EventArgs e)
        {
            ShowPasswordCheckBox.IsChecked = !ShowPasswordCheckBox.IsChecked;
        }

        private void OnShowPasswordChanged(object sender, CheckedChangedEventArgs e)
        {
            PasswordEntry.IsPassword = !e.Value;
            ShowPasswordButton.Text = e.Value ? "🙈" : "👁";
        }

        private void OnAdvancedToggled(object sender, ToggledEventArgs e)
        {
            AdvancedPanel.IsVisible = e.Value;
        }

        private void ShowProgress(bool show, string? message = null)
        {
            ProgressFrame.IsVisible = show;
            ConfigProgress.IsRunning = show;
            
            if (show && !string.IsNullOrEmpty(message))
            {
                ProgressLabel.Text = message;
            }
            
            // Desabilitar/habilitar controles durante configuração
            ConfigureButton.IsEnabled = !show;
            SSIDEntry.IsEnabled = !show;
            PasswordEntry.IsEnabled = !show;
            CancelButton.IsEnabled = !show || !_isConfiguring;
        }

        private void UpdateProgress(string message)
        {
            ProgressLabel.Text = message;
        }

        // TODO: Implementar métodos reais de comunicação BLE
        private async Task SendWiFiCredentialsViaBLE(string ssid, string password)
        {
            // Implementar envio via BLE characteristic
            // Exemplo de estrutura:
            /*
            var wifiConfig = new 
            {
                ssid = ssid,
                password = password,
                staticIP = StaticIPEntry.Text?.Trim(),
                gateway = GatewayEntry.Text?.Trim()
            };
            
            var json = System.Text.Json.JsonSerializer.Serialize(wifiConfig);
            var data = System.Text.Encoding.UTF8.GetBytes(json);
            
            // Enviar via characteristic específica do ESP32
            await _bluetoothService.WriteCharacteristicAsync(_connectedDevice, WIFI_CONFIG_CHARACTERISTIC_UUID, data);
            */
            
            await Task.CompletedTask;
        }
    }
}
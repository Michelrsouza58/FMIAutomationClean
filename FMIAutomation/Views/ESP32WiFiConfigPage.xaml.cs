using Microsoft.Maui.Controls;
using System;
using FMIAutomation.Services;
using Microsoft.Maui.ApplicationModel;

namespace FMIAutomation.Views
{
    public partial class ESP32WiFiConfigPage : ContentPage
    {
        private readonly IBluetoothService _bluetoothService;

        public ESP32WiFiConfigPage()
        {
            InitializeComponent();
            _bluetoothService = DependencyService.Get<IBluetoothService>();
        }

        private async void OnConfigureWiFiClicked(object sender, EventArgs e)
        {
            var ssid = SSIDEntry.Text?.Trim();
            var password = PasswordEntry.Text?.Trim();

            if (string.IsNullOrEmpty(ssid))
            {
                await DisplayAlert("❌ Erro", "Por favor, digite o nome da rede WiFi (SSID)", "OK");
                return;
            }

            // Verificar se Bluetooth está ativado
            if (_bluetoothService != null && !await _bluetoothService.IsBluetoothEnabledAsync())
            {
                bool ativar = await DisplayAlert("Bluetooth desligado", "O Bluetooth do seu telefone está desligado. Para configurar o ESP32, é necessário ativar o Bluetooth.", "Ativar Bluetooth", "Cancelar");
                if (ativar)
                {
                    try
                    {
                        // Abrir configurações do Bluetooth do sistema
                        await Launcher.Default.OpenAsync("bluetooth://");
                    }
                    catch
                    {
                        await DisplayAlert("Erro", "Não foi possível abrir as configurações de Bluetooth. Ative manualmente nas configurações do sistema.", "OK");
                    }
                }
                return;
            }

            await ConfigureESP32WiFi(ssid, password);
        }

        private async System.Threading.Tasks.Task ConfigureESP32WiFi(string ssid, string password)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[ESP32-WIFI] Configurando WiFi no ESP32:");
                System.Diagnostics.Debug.WriteLine($"[ESP32-WIFI] SSID: {ssid}");
                System.Diagnostics.Debug.WriteLine($"[ESP32-WIFI] Password: {new string('*', password?.Length ?? 0)}");

                // Envio real via BLE characteristic
                bool configurationSuccess = false;
                if (_bluetoothService != null)
                {
                    configurationSuccess = await _bluetoothService.SendWiFiCredentialsAsync(ssid, password);
                }

                if (configurationSuccess)
                {
                    await DisplayAlert("✅ Sucesso", $"WiFi configurado com sucesso!\n\nO ESP32 está agora conectado à rede '{ssid}'.", "OK");
                }
                else
                {
                    await DisplayAlert("❌ Erro", "Falha ao configurar WiFi. Verifique as credenciais e tente novamente.", "OK");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ESP32-WIFI] ❌ Erro: {ex.Message}");
                await DisplayAlert("❌ Erro", $"Erro ao configurar WiFi: {ex.Message}", "OK");
            }
        }
    }
}
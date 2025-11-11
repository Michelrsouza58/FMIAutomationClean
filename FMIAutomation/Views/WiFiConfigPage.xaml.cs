using Microsoft.Maui.Controls;
using Microsoft.Maui.Networking;
using FMIAutomation.Models;
using FMIAutomation.Services;

namespace FMIAutomation.Views;

public partial class WiFiConfigPage : ContentPage
{
    private readonly IBluetoothService _bluetoothService;
    private BluetoothDevice _connectedDevice;

    public WiFiConfigPage(BluetoothDevice device)
    {
        InitializeComponent();
        _bluetoothService = DependencyService.Get<IBluetoothService>();
        _connectedDevice = device;
        
        DeviceNameLabel.Text = $"Dispositivo: {device.Name}";
        
        // Verificar status WiFi ao carregar
        CheckWiFiStatus();
    }

    private async void OnRefreshStatusClicked(object sender, EventArgs e)
    {
        RefreshStatusButton.IsEnabled = false;
        RefreshStatusButton.Text = "🔄 Verificando...";
        
        await CheckWiFiStatus();
        
        RefreshStatusButton.IsEnabled = true;
        RefreshStatusButton.Text = "🔄 Verificar Novamente";
    }

    private async Task CheckWiFiStatus()
    {
        try
        {
            System.Diagnostics.Debug.WriteLine("[WIFI-CONFIG] 📱 Verificando status WiFi do celular...");
            
            var current = Connectivity.NetworkAccess;
            System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] 📶 NetworkAccess: {current}");
            
            if (current == NetworkAccess.Internet)
            {
                // Celular conectado ao WiFi
                var profiles = Connectivity.ConnectionProfiles;
                bool hasWiFi = profiles.Contains(ConnectionProfile.WiFi);
                
                System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] 📡 Profiles: {string.Join(", ", profiles)}");
                System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] 📶 Has WiFi: {hasWiFi}");
                
                if (hasWiFi)
                {
                    ShowConnectedState();
                }
                else
                {
                    ShowDisconnectedState();
                }
            }
            else
            {
                ShowDisconnectedState();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] ❌ Erro ao verificar WiFi: {ex.Message}");
            ShowDisconnectedState();
        }
    }

    private void ShowConnectedState()
    {
        System.Diagnostics.Debug.WriteLine("[WIFI-CONFIG] ✅ Mostrando estado conectado");
        
        ConnectedLayout.IsVisible = true;
        DisconnectedLayout.IsVisible = false;
        WiFiConfigFrame.IsVisible = true;
        
        // Tentar obter o nome da rede atual
        string currentNetwork = GetCurrentWiFiName();
        CurrentNetworkLabel.Text = $"Rede atual: {currentNetwork}";
        SSIDEntry.Text = currentNetwork;
        
        System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] 📶 Rede detectada: {currentNetwork}");
    }

    private void ShowDisconnectedState()
    {
        System.Diagnostics.Debug.WriteLine("[WIFI-CONFIG] ❌ Mostrando estado desconectado");
        
        ConnectedLayout.IsVisible = false;
        DisconnectedLayout.IsVisible = true;
        WiFiConfigFrame.IsVisible = false;
    }

    private string GetCurrentWiFiName()
    {
        try
        {
            // No MAUI, não temos acesso direto ao nome da rede WiFi por questões de privacidade
            // Retornar um placeholder que o usuário pode editar se necessário
            return "Rede WiFi Atual";
        }
        catch
        {
            return "Rede Desconhecida";
        }
    }

    private async void OnConnectClicked(object sender, EventArgs e)
    {
        try
        {
            ConnectButton.IsEnabled = false;
            ConnectButton.Text = "🔄 Conectando...";
            StatusLabel.IsVisible = true;
            StatusLabel.TextColor = Colors.Orange;
            StatusLabel.Text = "Enviando configurações para o ESP32...";
            
            string ssid = SSIDEntry.Text?.Trim();
            string password = PasswordEntry.Text?.Trim();
            
            System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] 🔧 Configurando ESP32: SSID='{ssid}'");
            
            if (string.IsNullOrEmpty(ssid))
            {
                StatusLabel.TextColor = Colors.Red;
                StatusLabel.Text = "❌ Por favor, informe o nome da rede";
                return;
            }
            
            if (string.IsNullOrEmpty(password))
            {
                StatusLabel.TextColor = Colors.Red;
                StatusLabel.Text = "❌ Por favor, informe a senha da rede";
                return;
            }
            
            // Simular envio para ESP32 (implementar comunicação BLE aqui)
            await SendWiFiConfigToESP32(ssid, password);
            
            StatusLabel.TextColor = Colors.Green;
            StatusLabel.Text = "✅ Configuração enviada com sucesso!";
            
            // Aguardar um pouco e voltar
            await Task.Delay(2000);
            await Navigation.PopAsync();
            
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] ❌ Erro ao conectar: {ex.Message}");
            StatusLabel.TextColor = Colors.Red;
            StatusLabel.Text = $"❌ Erro: {ex.Message}";
        }
        finally
        {
            ConnectButton.IsEnabled = true;
            ConnectButton.Text = "🔗 Conectar ESP32 ao WiFi";
        }
    }

    private async Task SendWiFiConfigToESP32(string ssid, string password)
    {
        // TODO: Implementar comunicação BLE com ESP32 para enviar credenciais WiFi
        System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] 📡 Enviando para ESP32:");
        System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] - SSID: {ssid}");
        System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] - Password: [HIDDEN]");
        
        // Simular envio
        await Task.Delay(2000);
        
        System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] ✅ Configuração enviada com sucesso");
    }

    private async void OnBackClicked(object sender, EventArgs e)
    {
        System.Diagnostics.Debug.WriteLine("[WIFI-CONFIG] ⬅️ Voltando para tela anterior");
        await Navigation.PopAsync();
    }
}
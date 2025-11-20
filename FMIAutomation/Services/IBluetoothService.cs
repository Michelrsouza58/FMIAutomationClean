using FMIAutomation.Models;
using System.Collections.ObjectModel;

namespace FMIAutomation.Services
{
    public interface IBluetoothService
    {
        /// <summary>
        /// Verifica se as permissões de Bluetooth foram concedidas
        /// </summary>
        Task<bool> CheckPermissionsAsync();
        
        /// <summary>
        /// Solicita permissões de Bluetooth ao usuário
        /// </summary>
        Task<bool> RequestPermissionsAsync();
        
        /// <summary>
        /// Verifica se o Bluetooth está habilitado no dispositivo
        /// </summary>
        Task<bool> IsBluetoothEnabledAsync();
        
        /// <summary>
        /// Habilita o Bluetooth (solicita ao usuário)
        /// </summary>
        Task<bool> EnableBluetoothAsync();
        
        /// <summary>
        /// Inicia o scan por dispositivos Bluetooth
        /// </summary>
        Task<bool> StartScanAsync();
        
        /// <summary>
        /// Para o scan por dispositivos Bluetooth
        /// </summary>
        Task StopScanAsync();
        
        /// <summary>
        /// Obtém a lista de dispositivos descobertos
        /// </summary>
        Task<ObservableCollection<BluetoothDevice>> GetDiscoveredDevicesAsync();
        
        /// <summary>
        /// Obtém a lista de dispositivos pareados
        /// </summary>
        Task<ObservableCollection<BluetoothDevice>> GetPairedDevicesAsync();
        
        /// <summary>
        /// Tenta parear com um dispositivo
        /// </summary>
        Task<bool> PairDeviceAsync(BluetoothDevice device);
        
        /// <summary>
        /// Conecta com um dispositivo
        /// </summary>
        Task<bool> ConnectDeviceAsync(BluetoothDevice device);
        
        /// <summary>
        /// Desconecta de um dispositivo
        /// </summary>
        Task<bool> DisconnectDeviceAsync(BluetoothDevice device);
        
        /// <summary>
        /// Remove o pareamento com um dispositivo
        /// </summary>
        Task<bool> UnpairDeviceAsync(BluetoothDevice device);
        
        /// <summary>
        /// Inicia o processo de pareamento entre dois dispositivos específicos
        /// </summary>
        Task<bool> PairDevicesAsync(BluetoothDevice device1, BluetoothDevice device2);
        
        /// <summary>
        /// Verifica se dois dispositivos podem se parear
        /// </summary>
        Task<bool> CanDevicesPairAsync(BluetoothDevice device1, BluetoothDevice device2);
        
        /// <summary>
        /// Torna o dispositivo atual descobrível por outros dispositivos
        /// </summary>
        Task<bool> MakeDiscoverableAsync(int durationSeconds = 120);
        
        /// <summary>
        /// Para de tornar o dispositivo descobrível
        /// </summary>
        Task<bool> StopDiscoverableAsync();
        
        /// <summary>
        /// Envia as credenciais WiFi para o ESP32 via BLE characteristic.
        /// </summary>
        Task<bool> SendWiFiCredentialsAsync(string ssid, string password);
        
        /// <summary>
        /// Evento disparado quando um novo dispositivo é descoberto
        /// </summary>
        event EventHandler<BluetoothDevice>? DeviceDiscovered;
        
        /// <summary>
        /// Evento disparado quando o status do scan muda
        /// </summary>
        event EventHandler<bool>? ScanStatusChanged;
        
        /// <summary>
        /// Evento disparado quando o status de conexão de um dispositivo muda
        /// </summary>
        event EventHandler<BluetoothDevice>? DeviceConnectionChanged;
        
        /// <summary>
        /// Evento disparado quando uma primeira conexão com ESP32 é estabelecida
        /// </summary>
        event EventHandler<BluetoothDevice>? FirstConnectionEstablished;
        
        /// <summary>
        /// Evento disparado para mostrar configuração WiFi
        /// </summary>
        event EventHandler<BluetoothDevice>? ShowWiFiConfig;
        
        /// <summary>
        /// Reseta completamente a conexão Bluetooth (limpa cache, desconecta dispositivos)
        /// </summary>
        Task ResetBluetoothConnectionAsync();
    }
}
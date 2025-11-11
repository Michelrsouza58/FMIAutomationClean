using Microsoft.Maui.Storage;
using System.Text.Json;

namespace FMIAutomation.Services
{
    public class PairedDevice
    {
        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public DateTime LastConnected { get; set; }
        public DateTime FirstPaired { get; set; }
        public bool AutoConnect { get; set; }
        public string? CustomName { get; set; }
        public Dictionary<string, string> AdditionalInfo { get; set; } = new();
    }

    public interface IDeviceStorageService
    {
        Task SavePairedDeviceAsync(PairedDevice device);
        Task<List<PairedDevice>> GetPairedDevicesAsync();
        Task<PairedDevice?> GetDeviceByAddressAsync(string address);
        Task RemovePairedDeviceAsync(string address);
        Task UpdateLastConnectionAsync(string address);
        Task ClearAllPairedDevicesAsync();
        Task<bool> IsDevicePairedAsync(string address);
    }

    public class DeviceStorageService : IDeviceStorageService
    {
        private const string PAIRED_DEVICES_KEY = "paired_esp32_devices";
        
        public async Task SavePairedDeviceAsync(PairedDevice device)
        {
            try
            {
                var pairedDevices = await GetPairedDevicesAsync();
                
                // Remover se já existe (para atualizar)
                pairedDevices.RemoveAll(d => d.Address.Equals(device.Address, StringComparison.OrdinalIgnoreCase));
                
                // Adicionar/atualizar
                device.LastConnected = DateTime.Now;
                pairedDevices.Add(device);
                
                var json = JsonSerializer.Serialize(pairedDevices);
                await SecureStorage.Default.SetAsync(PAIRED_DEVICES_KEY, json);
                
                System.Diagnostics.Debug.WriteLine($"[DEVICE-STORAGE] ✅ Dispositivo salvo: {device.Name} ({device.Address})");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DEVICE-STORAGE] ❌ Erro ao salvar dispositivo: {ex.Message}");
            }
        }

        public async Task<List<PairedDevice>> GetPairedDevicesAsync()
        {
            try
            {
                var json = await SecureStorage.Default.GetAsync(PAIRED_DEVICES_KEY);
                if (string.IsNullOrEmpty(json))
                {
                    System.Diagnostics.Debug.WriteLine("[DEVICE-STORAGE] Nenhum dispositivo pareado encontrado");
                    return new List<PairedDevice>();
                }

                var devices = JsonSerializer.Deserialize<List<PairedDevice>>(json) ?? new List<PairedDevice>();
                System.Diagnostics.Debug.WriteLine($"[DEVICE-STORAGE] 📱 {devices.Count} dispositivos pareados carregados");
                return devices;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DEVICE-STORAGE] ❌ Erro ao carregar dispositivos: {ex.Message}");
                return new List<PairedDevice>();
            }
        }

        public async Task<PairedDevice?> GetDeviceByAddressAsync(string address)
        {
            var devices = await GetPairedDevicesAsync();
            return devices.FirstOrDefault(d => d.Address.Equals(address, StringComparison.OrdinalIgnoreCase));
        }

        public async Task RemovePairedDeviceAsync(string address)
        {
            try
            {
                var pairedDevices = await GetPairedDevicesAsync();
                var removed = pairedDevices.RemoveAll(d => d.Address.Equals(address, StringComparison.OrdinalIgnoreCase));
                
                if (removed > 0)
                {
                    var json = JsonSerializer.Serialize(pairedDevices);
                    await SecureStorage.Default.SetAsync(PAIRED_DEVICES_KEY, json);
                    System.Diagnostics.Debug.WriteLine($"[DEVICE-STORAGE] ✅ Dispositivo removido: {address}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DEVICE-STORAGE] ❌ Erro ao remover dispositivo: {ex.Message}");
            }
        }

        public async Task UpdateLastConnectionAsync(string address)
        {
            try
            {
                var device = await GetDeviceByAddressAsync(address);
                if (device != null)
                {
                    device.LastConnected = DateTime.Now;
                    await SavePairedDeviceAsync(device);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DEVICE-STORAGE] ❌ Erro ao atualizar última conexão: {ex.Message}");
            }
        }

        public async Task ClearAllPairedDevicesAsync()
        {
            try
            {
                SecureStorage.Default.Remove(PAIRED_DEVICES_KEY);
                System.Diagnostics.Debug.WriteLine("[DEVICE-STORAGE] ✅ Todos os dispositivos pareados foram removidos");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DEVICE-STORAGE] ❌ Erro ao limpar dispositivos: {ex.Message}");
            }
        }

        public async Task<bool> IsDevicePairedAsync(string address)
        {
            var device = await GetDeviceByAddressAsync(address);
            return device != null;
        }
    }
}
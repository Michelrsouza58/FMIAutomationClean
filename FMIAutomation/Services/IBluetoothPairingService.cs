using FMIAutomation.Models;

namespace FMIAutomation.Services
{
    public interface IBluetoothPairingService
    {
        Task<bool> PairDeviceAsync(BluetoothDevice device);
        Task<bool> UnpairDeviceAsync(BluetoothDevice device);
        Task<bool> IsDevicePairedAsync(string deviceAddress);
        event EventHandler<PairingRequestEventArgs>? PairingRequested;
        event EventHandler<PairingResultEventArgs>? PairingCompleted;
    }

    public class PairingRequestEventArgs : EventArgs
    {
        public string DeviceName { get; set; } = string.Empty;
        public string DeviceAddress { get; set; } = string.Empty;
        public string? PassKey { get; set; }
        public PairingType PairingType { get; set; }
        public TaskCompletionSource<bool> ResponseSource { get; set; } = new();
    }

    public class PairingResultEventArgs : EventArgs
    {
        public string DeviceAddress { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public enum PairingType
    {
        None,
        Pin,
        Numeric,
        Consent
    }
}
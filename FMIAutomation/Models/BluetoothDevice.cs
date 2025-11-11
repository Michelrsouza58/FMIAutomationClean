using System.ComponentModel;

namespace FMIAutomation.Models
{
    public enum BluetoothDeviceType
    {
        Unknown,
        Phone,
        Computer,
        Audio,
        Input,
        Headset,
        Camera,
        Printer,
        Wearable,
        BLE,
        Classic
    }
    
    public class BluetoothDevice : INotifyPropertyChanged
    {
        private bool _isConnected;
        private bool _isPaired;
        private int _signalStrength;
        
        public string? Name { get; set; }
        public string? Address { get; set; }
        
        public bool IsPaired 
        { 
            get => _isPaired;
            set 
            { 
                if (_isPaired != value)
                {
                    _isPaired = value;
                    OnPropertyChanged(nameof(IsPaired));
                    OnPropertyChanged(nameof(StatusText));
                    OnPropertyChanged(nameof(ConnectionIcon));
                    OnPropertyChanged(nameof(PairButtonText));
                    OnPropertyChanged(nameof(PairButtonColor));
                    OnPropertyChanged(nameof(CanPair));
                }
            }
        }
        
        public bool IsConnected 
        { 
            get => _isConnected;
            set 
            { 
                if (_isConnected != value)
                {
                    _isConnected = value;
                    OnPropertyChanged(nameof(IsConnected));
                    OnPropertyChanged(nameof(StatusText));
                    OnPropertyChanged(nameof(ConnectionStatusColor));
                    OnPropertyChanged(nameof(ConnectionIcon));
                    OnPropertyChanged(nameof(ConnectButtonText));
                    OnPropertyChanged(nameof(ConnectButtonColor));
                }
            }
        }
        
        public int SignalStrength 
        { 
            get => _signalStrength;
            set 
            { 
                if (_signalStrength != value)
                {
                    _signalStrength = value;
                    OnPropertyChanged(nameof(SignalStrength));
                    OnPropertyChanged(nameof(SignalStrengthText));
                }
            }
        }
        
        public BluetoothDeviceType DeviceType { get; set; } = BluetoothDeviceType.Unknown;
        
        public DateTime LastSeen { get; set; } = DateTime.Now;
        
        // Propriedades calculadas para a UI
        public string StatusText => IsConnected ? "Conectado" : (IsPaired ? "Pareado" : "Disponível");
        
        public Color ConnectionStatusColor => IsConnected ? Colors.Green : (IsPaired ? Colors.Blue : Colors.Gray);
        
        public string SignalStrengthText 
        { 
            get 
            { 
                if (SignalStrength >= -50) return "Excelente";
                if (SignalStrength >= -60) return "Bom";
                if (SignalStrength >= -70) return "Regular";
                return "Fraco";
            }
        }
        
        public string DeviceIcon 
        { 
            get 
            {
                return DeviceType switch
                {
                    BluetoothDeviceType.Phone => "📱",
                    BluetoothDeviceType.Computer => "💻",
                    BluetoothDeviceType.Audio => "🎧",
                    BluetoothDeviceType.Headset => "🎤",
                    BluetoothDeviceType.Input => "⌨️",
                    BluetoothDeviceType.Camera => "📷",
                    BluetoothDeviceType.Printer => "🖨️",
                    BluetoothDeviceType.Wearable => "⌚",
                    _ => "📶"
                };
            }
        }
        
        public string SignalIcon 
        { 
            get 
            {
                if (SignalStrength >= -50) return "📶";
                if (SignalStrength >= -60) return "📵";
                if (SignalStrength >= -70) return "📵";
                return "🚫";
            }
        }
        
        public string ConnectionIcon 
        { 
            get 
            {
                if (IsConnected) return "🟢";
                if (IsPaired) return "🔵";
                return "⚪";
            }
        }
        
        public string PairButtonText 
        { 
            get 
            {
                if (IsPaired) return "✅ Pareado";
                return "🔗 Parear";
            }
        }
        
        public Color PairButtonColor 
        { 
            get 
            {
                if (IsPaired) return Colors.Green;
                return Colors.Orange;
            }
        }
        
        public string ConnectButtonText 
        { 
            get 
            {
                if (IsConnected) return "🔌 Desconectar";
                return "🔗 Conectar";
            }
        }
        
        public Color ConnectButtonColor 
        { 
            get 
            {
                if (IsConnected) return Colors.Red;
                return Colors.Blue;
            }
        }
        
        public bool CanPair 
        { 
            get 
            {
                return !IsPaired;
            }
        }
        
        public event PropertyChangedEventHandler? PropertyChanged;
        
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        
        public override string ToString()
        {
            return $"{Name} ({Address}) - {StatusText}";
        }
        
        public override bool Equals(object? obj)
        {
            if (obj is BluetoothDevice other)
            {
                return Address?.Equals(other.Address, StringComparison.OrdinalIgnoreCase) == true;
            }
            return false;
        }
        
        public override int GetHashCode()
        {
            return Address?.GetHashCode() ?? 0;
        }
    }
}

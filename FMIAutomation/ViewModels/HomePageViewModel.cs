using System.Collections.ObjectModel;
using System.Windows.Input;
using FMIAutomation.Models;
using FMIAutomation.Services;
using Microsoft.Maui.Controls;
using System.Linq;

namespace FMIAutomation.ViewModels
{
    public class HomePageViewModel : BindableObject
    {
        public ObservableCollection<BluetoothDeviceViewModel> Devices { get; set; } = new();

        private readonly IBluetoothService _bluetoothService;

        public HomePageViewModel()
        {
            _bluetoothService = DependencyService.Get<IBluetoothService>() ?? new BluetoothService();
            LoadDevices();
            _bluetoothService.DeviceDiscovered += OnDeviceDiscovered;
            _bluetoothService.DeviceConnectionChanged += OnDeviceConnectionChanged;
        }

        private void LoadDevices()
        {
            Devices.Clear();
            if (_bluetoothService is BluetoothService concreteService)
            {
                foreach (var device in concreteService.GetDiscoveredDevices())
                {
                    Devices.Add(new BluetoothDeviceViewModel(device));
                }
            }
        }

        private void OnDeviceDiscovered(object sender, BluetoothDevice device)
        {
            var existing = Devices.FirstOrDefault(d => d.Address == device.Address);
            if (existing == null)
                Devices.Add(new BluetoothDeviceViewModel(device));
            else
                existing.Update(device);
        }

        private void OnDeviceConnectionChanged(object sender, BluetoothDevice device)
        {
            var existing = Devices.FirstOrDefault(d => d.Address == device.Address);
            if (existing != null)
                existing.Update(device);
        }
    }

    public class BluetoothDeviceViewModel : BindableObject
    {
        public string Name { get; set; }
        public string Address { get; set; }
        public string StatusText { get; set; }
        public string StatusColor { get; set; }

        public BluetoothDeviceViewModel(BluetoothDevice device)
        {
            Update(device);
        }

        public void Update(BluetoothDevice device)
        {
            Name = device.Name ?? "Dispositivo BLE";
            Address = device.Address;
            StatusText = device.IsConnected ? "Online" : "Offline";
            StatusColor = device.IsConnected ? "#4CAF50" : "#757575";
            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(Address));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusColor));
        }
    }
}

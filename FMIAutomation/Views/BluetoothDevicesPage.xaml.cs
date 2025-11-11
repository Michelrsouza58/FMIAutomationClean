using Microsoft.Maui.Controls;
using FMIAutomation.Services;
using FMIAutomation.Models;

namespace FMIAutomation.Views
{
    public partial class BluetoothDevicesPage : ContentPage
    {
        private readonly IBluetoothService _bluetoothService;
        private readonly IPermissionService _permissionService;
        private readonly IBluetoothPairingService _pairingService;
        private readonly IDeviceStorageService _deviceStorage;
        private PairingRequestEventArgs? _currentPairingRequest;
        
        public BluetoothDevicesPage(IBluetoothService bluetoothService, IPermissionService permissionService, IBluetoothPairingService pairingService, IDeviceStorageService deviceStorage)
        {
            InitializeComponent();
            
            _bluetoothService = bluetoothService;
            _permissionService = permissionService;
            _pairingService = pairingService;
            _deviceStorage = deviceStorage;
            
            // Configurar eventos de pareamento
            _pairingService.PairingRequested += OnPairingRequested;
            _pairingService.PairingCompleted += OnPairingCompleted;
            
            // Configurar evento de primeira conexão ESP32
            _bluetoothService.FirstConnectionEstablished += OnFirstConnectionEstablished;
            _bluetoothService.ShowWiFiConfig += OnShowWiFiConfig;
            
            // Criar ViewModel com os serviços injetados
            var vm = new ViewModels.BluetoothDevicesViewModel(_bluetoothService, _permissionService);
            this.BindingContext = vm;
            
            // Configurar evento do botão de scan ESP32
            ScanDevicesBtn.Clicked += async (s, e) => await StartESP32Scan();
            
            // Inscrever-se para mudanças de tema
            ThemeService.ThemeChanged += OnThemeChanged;
            
            LoadMockDevices();
        }

        private void OnThemeChanged(object? sender, ThemeService.AppTheme newTheme)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                // Força a atualização das cores
                this.BackgroundColor = (Color)Application.Current!.Resources["BackgroundColor"];
            });
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            
            // Desinscrever-se dos eventos para evitar vazamentos de memória
            ThemeService.ThemeChanged -= OnThemeChanged;
            
            // Desconectar eventos Bluetooth apenas quando sair da página
            System.Diagnostics.Debug.WriteLine("[BluetoothScan] 🔌 Desconectando eventos Bluetooth ao sair da página...");
            _bluetoothService.DeviceDiscovered -= OnDeviceDiscovered;
            _bluetoothService.ScanStatusChanged -= OnScanStatusChanged;
            
            // Desconectar eventos de pareamento
            _pairingService.PairingRequested -= OnPairingRequested;
            _pairingService.PairingCompleted -= OnPairingCompleted;
            
            // Desconectar evento de primeira conexão
            _bluetoothService.FirstConnectionEstablished -= OnFirstConnectionEstablished;
            _bluetoothService.ShowWiFiConfig -= OnShowWiFiConfig;
        }

        private void MoveDeviceToConnected(BluetoothDevice device)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[DEVICE-MOVE] Movendo {device.Name} para conectados");
                
                // Remover da lista de disponíveis
                var deviceToRemove = _availableDevices.FirstOrDefault(d => d.Address == device.Address);
                if (deviceToRemove != null)
                {
                    _availableDevices.Remove(deviceToRemove);
                    
                    // Marcar como pareado e conectado
                    device.IsPaired = true;
                    device.IsConnected = true;
                    
                    // Adicionar à lista de conectados
                    _connectedDevices.Add(device);
                    
                    // Atualizar UI
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        // Atualizar disponíveis
                        AvailableDevicesCollection.ItemsSource = null;
                        AvailableDevicesCollection.ItemsSource = _availableDevices;
                        
                        // Atualizar conectados
                        ConnectedDevicesCollection.ItemsSource = null;
                        ConnectedDevicesCollection.ItemsSource = _connectedDevices;
                        
                        // Esconder estado vazio se não há mais dispositivos disponíveis
                        EmptyStateSection.IsVisible = !_connectedDevices.Any();
                    });
                    
                    System.Diagnostics.Debug.WriteLine($"[DEVICE-MOVE] ✅ {device.Name} movido com sucesso");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DEVICE-MOVE] ❌ Erro ao mover dispositivo: {ex.Message}");
            }
        }
        
        private async Task StartESP32Scan()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[ESP32-PAGE] ==================== SCAN ESP32 INICIADO ====================");
                // Primeiro, solicitar permissões Bluetooth
                System.Diagnostics.Debug.WriteLine("[ESP32-SCAN] Verificando permissões...");
                
                var hasPermissions = await _permissionService.CheckBluetoothPermissionsAsync();
                if (!hasPermissions)
                {
                    System.Diagnostics.Debug.WriteLine("[ESP32-SCAN] Solicitando permissões ao usuário...");
                    var granted = await _permissionService.RequestBluetoothPermissionsAsync();
                    
                    if (!granted)
                    {
                        await DisplayAlert("Permissões Necessárias", 
                            "Para buscar dispositivos ESP32, é necessário conceder permissão de Bluetooth. " +
                            "Você pode fazer isso nas configurações do app.", "OK");
                        return;
                    }
                }

                // Mostrar indicador de scan
                ScanStatusFrame.IsVisible = true;
                ScanIndicator.IsRunning = true;
                ScanStatusLabel.Text = "🔍 Procurando dispositivos ESP32...";
                EmptyStateSection.IsVisible = false;

                System.Diagnostics.Debug.WriteLine("[ESP32-SCAN] Iniciando busca por ESP32...");
                
                // Limpar dispositivos anteriores
                AvailableDevicesCollection.ItemsSource = null;
                
                // Configurar callback para dispositivos encontrados
                _bluetoothService.DeviceDiscovered += OnDeviceDiscovered;
                _bluetoothService.ScanStatusChanged += OnScanStatusChanged;
                
                // Iniciar scan real
                System.Diagnostics.Debug.WriteLine("[PAGE] Chamando _bluetoothService.StartScanAsync()...");
                var scanStarted = await _bluetoothService.StartScanAsync();
                System.Diagnostics.Debug.WriteLine($"[PAGE] StartScanAsync retornou: {scanStarted}");
                
                if (!scanStarted)
                {
                    // Falha ao iniciar scan
                    ScanIndicator.IsRunning = false;
                    ScanStatusLabel.Text = "Erro ao iniciar escaneamento Bluetooth";
                    await Task.Delay(2000);
                    ScanStatusFrame.IsVisible = false;
                    EmptyStateSection.IsVisible = true;
                    
                    await DisplayAlert("Erro", "Não foi possível iniciar o escaneamento Bluetooth. Verifique se o Bluetooth está habilitado.", "OK");
                }
            }
            catch (Exception ex)
            {
                ScanIndicator.IsRunning = false;
                ScanStatusLabel.Text = $"Erro no scan: {ex.Message}";
                await DisplayAlert("Erro", $"Falha ao escanear dispositivos: {ex.Message}", "OK");
            }
        }

        private void LoadMockDevices()
        {
            // Inicializar lista de dispositivos conectados
            _connectedDevices = new List<BluetoothDevice>
            {
                new BluetoothDevice 
                { 
                    Name = "Dispositivo ESP32", 
                    Address = "AA:BB:CC:DD:EE:FF", 
                    IsPaired = true, 
                    IsConnected = true,
                    DeviceType = Models.BluetoothDeviceType.Computer
                }
            };
            
            // Inicializar lista de dispositivos disponíveis
            _availableDevices = new List<BluetoothDevice>();
            
            // Configurar ItemsSources
            ConnectedDevicesCollection.ItemsSource = _connectedDevices;
            AvailableDevicesCollection.ItemsSource = _availableDevices;
            
            // Se não há dispositivos conectados, mostrar estado vazio
            if (!_connectedDevices.Any())
            {
                EmptyStateSection.IsVisible = true;
            }
            else
            {
                EmptyStateSection.IsVisible = false;
            }
        }
        
        private void OnDeviceDiscovered(object? sender, Models.BluetoothDevice device)
        {
            System.Diagnostics.Debug.WriteLine($"[BluetoothScan] ===== EVENTO OnDeviceDiscovered DISPARADO =====");
            System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Dispositivo descoberto: {device.Name}");
            System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Endereço: {device.Address}");
            System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Tipo: {device.DeviceType}");
            System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Thread atual: {Thread.CurrentThread.ManagedThreadId}");
            
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] 🔄 Executando no MainThread...");
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Lista atual _availableDevices.Count: {_availableDevices.Count}");
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Lista atual _connectedDevices.Count: {_connectedDevices.Count}");
                    
                    // Verificar se o dispositivo já não está nas listas
                    var existsInAvailable = _availableDevices.Any(d => d.Address == device.Address);
                    var existsInConnected = _connectedDevices.Any(d => d.Address == device.Address);
                    
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Já existe em disponíveis: {existsInAvailable}");
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Já existe em conectados: {existsInConnected}");
                    
                    if (existsInAvailable || existsInConnected)
                    {
                        System.Diagnostics.Debug.WriteLine($"[BluetoothScan] ❌ Dispositivo já existe! Ignorando...");
                        return; // Dispositivo já existe
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] ➕ Adicionando dispositivo à lista de disponíveis...");
                    
                    // Adicionar à lista de dispositivos disponíveis
                    _availableDevices.Add(device);
                    
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] ✅ Dispositivo adicionado! Nova contagem: {_availableDevices.Count}");
                    
                    // Atualizar UI
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] 🔄 Atualizando ItemsSource da UI...");
                    AvailableDevicesCollection.ItemsSource = null;
                    AvailableDevicesCollection.ItemsSource = _availableDevices;
                    
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] ✅ ItemsSource atualizado!");
                    
                    // Esconder estado vazio se havia
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] EmptyStateSection.IsVisible antes: {EmptyStateSection.IsVisible}");
                    EmptyStateSection.IsVisible = false;
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] EmptyStateSection.IsVisible depois: {EmptyStateSection.IsVisible}");
                    
                    // Verificar visibilidade da CollectionView
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] AvailableDevicesCollection.IsVisible: {AvailableDevicesCollection.IsVisible}");
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] AvailableDevicesCollection.ItemsSource Count: {((List<BluetoothDevice>)AvailableDevicesCollection.ItemsSource)?.Count ?? 0}");
                    
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] ✅ Dispositivo adicionado à UI: {device.Name}");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Erro ao adicionar dispositivo à UI: {ex.Message}");
                }
            });
        }
        
        private void OnScanStatusChanged(object? sender, bool isScanning)
        {
            System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Status do scan mudou: {isScanning}");
            
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    if (!isScanning)
                    {
                        // Scan terminou
                        ScanIndicator.IsRunning = false;
                        
                        var deviceCount = (AvailableDevicesCollection.ItemsSource as List<Models.BluetoothDevice>)?.Count ?? 0;
                        ScanStatusLabel.Text = deviceCount > 0 
                            ? $"Encontrados {deviceCount} dispositivos" 
                            : "Nenhum dispositivo encontrado";
                        
                        // Esconder indicador após 2 segundos
                        Task.Run(async () =>
                        {
                            await Task.Delay(2000);
                            MainThread.BeginInvokeOnMainThread(() =>
                            {
                                ScanStatusFrame.IsVisible = false;
                                
                                // Mostrar estado vazio se nenhum dispositivo foi encontrado
                                if (deviceCount == 0)
                                {
                                    EmptyStateSection.IsVisible = true;
                                }
                            });
                        });
                        
                        // NÃO remover callbacks aqui pois o scan híbrido pode ainda estar processando dispositivos clássicos
                        System.Diagnostics.Debug.WriteLine("[BluetoothScan] 🎯 Mantendo eventos conectados para scan híbrido...");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[BluetoothScan] Erro ao atualizar status do scan: {ex.Message}");
                }
            });
        }

        private async Task TestBLEScan()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[TEST-BLE] ===== TESTE BLE ISOLADO =====");
                
                ScanStatusFrame.IsVisible = true;
                ScanIndicator.IsRunning = true;
                ScanStatusLabel.Text = "🔷 Testando scan BLE...";
                EmptyStateSection.IsVisible = false;
                
                // Limpar lista atual
                ConnectedDevicesCollection.ItemsSource = null;
                AvailableDevicesCollection.ItemsSource = null;
                
                // Testar apenas BLE
                if (await _bluetoothService.CheckPermissionsAsync())
                {
                    if (await _bluetoothService.IsBluetoothEnabledAsync())
                    {
                        await _bluetoothService.StartScanAsync();
                        
                        await Task.Delay(10000); // 10 segundos
                        await _bluetoothService.StopScanAsync();
                        
                        var devices = await _bluetoothService.GetDiscoveredDevicesAsync();
                        var bleDevices = devices.Where(d => d.DeviceType == FMIAutomation.Models.BluetoothDeviceType.BLE).ToList();
                        
                        System.Diagnostics.Debug.WriteLine($"[TEST-BLE] Encontrados {bleDevices.Count} dispositivos BLE");
                        AvailableDevicesCollection.ItemsSource = bleDevices;
                    }
                }
                
                ScanStatusFrame.IsVisible = false;
                ScanIndicator.IsRunning = false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TEST-BLE] Erro: {ex.Message}");
                ScanStatusFrame.IsVisible = false;
                ScanIndicator.IsRunning = false;
            }
        }

        private async Task TestClassicScan()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[TEST-CLASSIC] ===== TESTE BLUETOOTH CLÁSSICO ISOLADO =====");
                
                ScanStatusFrame.IsVisible = true;
                ScanIndicator.IsRunning = true;
                ScanStatusLabel.Text = "🔶 Testando scan Clássico...";
                EmptyStateSection.IsVisible = false;
                
                // TESTE: Simular o mesmo que acontece no híbrido
                System.Diagnostics.Debug.WriteLine("[TEST-CLASSIC] 🧪 Testando Task como no híbrido...");
                var testTask = Task.Run(async () =>
                {
                    System.Diagnostics.Debug.WriteLine("[TEST-CLASSIC] Task iniciada!");
                    await Task.Delay(1000);
                    System.Diagnostics.Debug.WriteLine("[TEST-CLASSIC] Após delay na Task!");
                    
                    // Chamar o scan clássico
                    await _bluetoothService.StartScanAsync();
                });
                
                System.Diagnostics.Debug.WriteLine("[TEST-CLASSIC] Task criada, aguardando...");
                
                // Limpar lista atual
                ConnectedDevicesCollection.ItemsSource = null;
                AvailableDevicesCollection.ItemsSource = null;
                
                // Forçar apenas scan clássico
                await TestClassicScanOnly();
                
                var devices = await _bluetoothService.GetDiscoveredDevicesAsync();
                var classicDevices = devices.Where(d => d.DeviceType == FMIAutomation.Models.BluetoothDeviceType.Classic).ToList();
                
                System.Diagnostics.Debug.WriteLine($"[TEST-CLASSIC] Encontrados {classicDevices.Count} dispositivos clássicos");
                AvailableDevicesCollection.ItemsSource = classicDevices;
                
                ScanStatusFrame.IsVisible = false;
                ScanIndicator.IsRunning = false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TEST-CLASSIC] Erro: {ex.Message}");
                ScanStatusFrame.IsVisible = false;
                ScanIndicator.IsRunning = false;
            }
        }

        private async Task TestClassicScanOnly()
        {
            // Simulação de scan clássico direto
#if ANDROID
            try
            {
                System.Diagnostics.Debug.WriteLine("[TEST-CLASSIC-DIRECT] Iniciando teste direto...");
                
                await Task.Run(() =>
                {
                    try
                    {
                        var client = new InTheHand.Net.Sockets.BluetoothClient();
                        System.Diagnostics.Debug.WriteLine("[TEST-CLASSIC-DIRECT] Cliente criado!");
                        
                        var devices = client.DiscoverDevices();
                        System.Diagnostics.Debug.WriteLine($"[TEST-CLASSIC-DIRECT] {devices.Count} dispositivos encontrados!");
                        
                        foreach (var device in devices)
                        {
                            System.Diagnostics.Debug.WriteLine($"[TEST-CLASSIC-DIRECT] - {device.DeviceName ?? "Sem nome"} ({device.DeviceAddress})");
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[TEST-CLASSIC-DIRECT] Erro: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TEST-CLASSIC-DIRECT] Erro externo: {ex.Message}");
            }
#else
            await Task.CompletedTask;
            System.Diagnostics.Debug.WriteLine("[TEST-CLASSIC-DIRECT] Não suportado nesta plataforma");
#endif
        }
        
        private BluetoothDevice? _selectedDeviceForPairing;
        private bool _isModalVisible = false;
        private List<BluetoothDevice> _connectedDevices = new();
        private List<BluetoothDevice> _availableDevices = new();

        private async void OnDeviceItemTapped(object sender, EventArgs e)
        {
            try
            {
                if (sender is Frame frame && frame.BindingContext is BluetoothDevice device)
                {
                    System.Diagnostics.Debug.WriteLine($"[BLE-CONNECT] 🔗 Conectando diretamente via BLE: {device.Name}");
                    
                    // Mostrar indicador de carregamento
                    await ShowLoadingIndicator($"Conectando ao {device.Name}...");
                    
                    // Conectar via BLE diretamente
                    var success = await _bluetoothService.ConnectDeviceAsync(device);
                    
                    await HideLoadingIndicator();
                    
                    if (success)
                    {
                        System.Diagnostics.Debug.WriteLine($"[BLE-CONNECT] ✅ Conectado com sucesso ao {device.Name}");
                        await DisplayAlert("Sucesso", $"Conectado ao {device.Name}!", "OK");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"[BLE-CONNECT] ❌ Falha ao conectar com {device.Name}");
                        await DisplayAlert("Erro", $"Não foi possível conectar ao {device.Name}. Verifique se o dispositivo está ligado e próximo.", "OK");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BLE-CONNECT] ❌ Erro ao conectar dispositivo: {ex.Message}");
                await HideLoadingIndicator();
                await DisplayAlert("Erro", $"Erro na conexão: {ex.Message}", "OK");
            }
        }

        private async void ShowPairingModal(BluetoothDevice device)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] Exibindo modal para {device.Name}");
                
                // Configurar informações do dispositivo
                ModalDeviceName.Text = device.Name ?? "Dispositivo Desconhecido";
                ModalDeviceAddress.Text = device.Address ?? "Endereço não disponível";
                ModalDeviceIcon.Text = device.DeviceIcon;
                
                // Resetar estado inicial
                PairingStatusLabel.Text = "Deseja parear com este dispositivo?";
                PairingIndicator.IsVisible = false;
                PairingIndicator.IsRunning = false;
                AnimationIcon.Text = "🔗";
                ConfirmPairingBtn.IsEnabled = true;
                CancelPairingBtn.Text = "✖️ Cancelar";
                
                // Mostrar modal
                PairingModal.IsVisible = true;
                _isModalVisible = true;
                
                // Animação de entrada
                PairingModalContent.Scale = 0.8;
                PairingModalContent.Opacity = 0;
                
                await Task.WhenAll(
                    PairingModalContent.ScaleTo(1.0, 300, Easing.BounceOut),
                    PairingModalContent.FadeTo(1.0, 200)
                );
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] Erro ao exibir modal: {ex.Message}");
            }
        }

        private async void HidePairingModal()
        {
            try
            {
                if (!_isModalVisible) return;
                
                System.Diagnostics.Debug.WriteLine("[PAIRING-MODAL] Ocultando modal");
                
                // Animação de saída
                await Task.WhenAll(
                    PairingModalContent.ScaleTo(0.8, 200, Easing.CubicIn),
                    PairingModalContent.FadeTo(0, 200)
                );
                
                PairingModal.IsVisible = false;
                _isModalVisible = false;
                _selectedDeviceForPairing = null;
                
                // Parar animações
                StopPairingAnimation();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] Erro ao ocultar modal: {ex.Message}");
            }
        }

        private async void StartPairingAnimation()
        {
            try
            {
                PulseCircle1.IsVisible = true;
                PulseCircle2.IsVisible = true;
                PairingIndicator.IsVisible = true;
                PairingIndicator.IsRunning = true;
                
                // Animação de pulso contínua
                var pulseAnimation1 = PulseCircle1.ScaleTo(1.5, 1000, Easing.SinInOut);
                var pulseAnimation2 = PulseCircle2.ScaleTo(1.3, 1200, Easing.SinInOut);
                
                await Task.WhenAll(pulseAnimation1, pulseAnimation2);
                
                // Loop da animação
                _ = Task.Run(async () =>
                {
                    while (_isModalVisible && PairingIndicator.IsRunning)
                    {
                        await MainThread.InvokeOnMainThreadAsync(async () =>
                        {
                            await Task.WhenAll(
                                PulseCircle1.ScaleTo(1.0, 500).ContinueWith(async _ => 
                                    await PulseCircle1.ScaleTo(1.5, 500)),
                                PulseCircle2.ScaleTo(1.0, 600).ContinueWith(async _ => 
                                    await PulseCircle2.ScaleTo(1.3, 600))
                            );
                        });
                        await Task.Delay(100);
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] Erro na animação: {ex.Message}");
            }
        }

        private void StopPairingAnimation()
        {
            try
            {
                PulseCircle1.IsVisible = false;
                PulseCircle2.IsVisible = false;
                PairingIndicator.IsVisible = false;
                PairingIndicator.IsRunning = false;
                
                // Resetar escalas
                PulseCircle1.Scale = 1.0;
                PulseCircle2.Scale = 1.0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] Erro ao parar animação: {ex.Message}");
            }
        }

        private void OnModalBackgroundTapped(object sender, EventArgs e)
        {
            HidePairingModal();
        }

        private void OnCancelPairingClicked(object sender, EventArgs e)
        {
            HidePairingModal();
        }

        private async void OnConfirmPairingClicked(object sender, EventArgs e)
        {
            try
            {
                if (_selectedDeviceForPairing == null) return;
                
                System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] Iniciando processo com {_selectedDeviceForPairing.Name}");
                
                // Para ESP32, vamos tentar conectar diretamente via BLE primeiro
                bool isESP32 = _selectedDeviceForPairing.Name?.Contains("FMI") == true || 
                              _selectedDeviceForPairing.Name?.Contains("ESP32") == true;
                
                if (isESP32)
                {
                    System.Diagnostics.Debug.WriteLine("[PAIRING-MODAL] 📡 Dispositivo ESP32 detectado - tentando conexão BLE direta");
                    
                    // Atualizar UI para modo BLE
                    PairingStatusLabel.Text = "Conectando via BLE...";
                    AnimationIcon.Text = "📡";
                    ConfirmPairingBtn.IsEnabled = false;
                    CancelPairingBtn.Text = "⏹️ Cancelar";
                    
                    // Iniciar animação
                    StartPairingAnimation();
                    
                    try
                    {
                        // Tentar conexão BLE direta
                        bool connectSuccess = await _bluetoothService.ConnectDeviceAsync(_selectedDeviceForPairing);
                        
                        StopPairingAnimation();
                        
                        if (connectSuccess)
                        {
                            // Sucesso BLE
                            AnimationIcon.Text = "✅";
                            PairingStatusLabel.Text = "Conectado via BLE!";
                            ConfirmPairingBtn.IsEnabled = false;
                            CancelPairingBtn.Text = "✅ Fechar";
                            
                            // Marcar como pareado também
                            _selectedDeviceForPairing.IsPaired = true;
                            MoveDeviceToConnected(_selectedDeviceForPairing);
                            
                            // Aguardar um momento para mostrar o sucesso
                            await Task.Delay(2000);
                            HidePairingModal();
                            return;
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine("[PAIRING-MODAL] ⚠️ Conexão BLE falhou, tentando pareamento clássico como backup...");
                            PairingStatusLabel.Text = "BLE falhou, tentando pareamento...";
                            AnimationIcon.Text = "🔄";
                        }
                    }
                    catch (Exception bleEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] ❌ Erro BLE: {bleEx.Message}");
                        StopPairingAnimation();
                        PairingStatusLabel.Text = "BLE falhou, tentando pareamento...";
                        AnimationIcon.Text = "🔄";
                    }
                }
                
                // Fallback: pareamento clássico
                System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] 🔗 Iniciando pareamento Bluetooth clássico com {_selectedDeviceForPairing.Name}");
                
                // Atualizar UI para modo de pareamento
                PairingStatusLabel.Text = "Pareando dispositivo...";
                AnimationIcon.Text = "⏳";
                ConfirmPairingBtn.IsEnabled = false;
                CancelPairingBtn.Text = "⏹️ Cancelar";
                
                // Iniciar animação
                StartPairingAnimation();
                
                // Tentar parear usando o serviço de pareamento dedicado
                bool success = await _pairingService.PairDeviceAsync(_selectedDeviceForPairing);
                
                // Parar animação
                StopPairingAnimation();
                
                if (success)
                {
                    // Sucesso no pareamento - agora vamos conectar
                    AnimationIcon.Text = "🔗";
                    PairingStatusLabel.Text = "Conectando ao dispositivo...";
                    
                    // Iniciar animação de conexão
                    StartPairingAnimation();
                    
                    try
                    {
                        // Tentar conectar após pareamento bem-sucedido
                        bool connectSuccess = await _bluetoothService.ConnectDeviceAsync(_selectedDeviceForPairing);
                        
                        // Parar animação de conexão
                        StopPairingAnimation();
                        
                        if (connectSuccess)
                        {
                            // Sucesso total
                            AnimationIcon.Text = "✅";
                            PairingStatusLabel.Text = "Dispositivo pareado e conectado!";
                            ConfirmPairingBtn.IsEnabled = false;
                            CancelPairingBtn.Text = "✅ Fechar";
                            
                            // Mover para lista de conectados
                            MoveDeviceToConnected(_selectedDeviceForPairing);
                            
                            // Aguardar um momento para mostrar o sucesso
                            await Task.Delay(2000);
                            HidePairingModal();
                        }
                        else
                        {
                            // Pareamento OK, mas falha na conexão
                            AnimationIcon.Text = "⚠️";
                            PairingStatusLabel.Text = "Pareado, mas falha na conexão. Tente conectar novamente.";
                            ConfirmPairingBtn.IsEnabled = true;
                            CancelPairingBtn.Text = "✖️ Fechar";
                        }
                    }
                    catch (Exception connectEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] Erro na conexão após pareamento: {connectEx.Message}");
                        
                        StopPairingAnimation();
                        AnimationIcon.Text = "⚠️";
                        PairingStatusLabel.Text = "Pareado, mas erro na conexão.";
                        ConfirmPairingBtn.IsEnabled = true;
                        CancelPairingBtn.Text = "✖️ Fechar";
                    }
                }
                else
                {
                    // Falha
                    AnimationIcon.Text = "❌";
                    PairingStatusLabel.Text = "Falha no pareamento. Tente novamente.";
                    ConfirmPairingBtn.IsEnabled = true;
                    CancelPairingBtn.Text = "✖️ Fechar";
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-MODAL] Erro no pareamento: {ex.Message}");
                
                StopPairingAnimation();
                AnimationIcon.Text = "❌";
                PairingStatusLabel.Text = $"Erro: {ex.Message}";
                ConfirmPairingBtn.IsEnabled = true;
                CancelPairingBtn.Text = "✖️ Fechar";
            }
        }

        // ========== MÉTODOS DE PAREAMENTO COM CONFIRMAÇÃO ==========

        private void OnPairingRequested(object? sender, PairingRequestEventArgs args)
        {
            System.Diagnostics.Debug.WriteLine($"[PAIRING-CONFIRMATION] 🔐 Solicitação de pareamento recebida para: {args.DeviceName}");
            System.Diagnostics.Debug.WriteLine($"[PAIRING-CONFIRMATION] 🔑 Tipo: {args.PairingType} | PassKey: {args.PassKey}");

            MainThread.BeginInvokeOnMainThread(() =>
            {
                _currentPairingRequest = args;
                ShowPairingConfirmationModal(args);
            });
        }

        private void OnPairingCompleted(object? sender, PairingResultEventArgs args)
        {
            System.Diagnostics.Debug.WriteLine($"[PAIRING-CONFIRMATION] 📨 Pareamento concluído: {args.DeviceAddress} = {args.Success}");
            
            MainThread.BeginInvokeOnMainThread(() =>
            {
                HidePairingConfirmationModal();
                
                if (args.Success)
                {
                    DisplayAlert("Sucesso", "Dispositivo pareado com sucesso!", "OK");
                    
                    // Atualizar listas se necessário
                    RefreshDeviceLists();
                }
                else
                {
                    DisplayAlert("Erro", args.ErrorMessage ?? "Falha no pareamento", "OK");
                }
            });
        }

        private void ShowPairingConfirmationModal(PairingRequestEventArgs args)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[PAIRING-CONFIRMATION] 🔄 Mostrando modal de confirmação...");
                
                // Configurar informações do dispositivo
                PairingDeviceNameLabel.Text = args.DeviceName;
                
                // Configurar código e mensagem baseado no tipo
                switch (args.PairingType)
                {
                    case PairingType.Numeric:
                        PairingCodeLabel.Text = args.PassKey ?? "000000";
                        PairingMessageLabel.Text = "Verifique se este código aparece no dispositivo ESP32 e confirme o pareamento.";
                        break;
                        
                    case PairingType.Consent:
                        PairingCodeLabel.Text = "✓";
                        PairingMessageLabel.Text = "Confirme se deseja parear com este dispositivo.";
                        break;
                        
                    case PairingType.Pin:
                        PairingCodeLabel.Text = "PIN";
                        PairingMessageLabel.Text = "Digite o PIN do dispositivo quando solicitado.";
                        break;
                        
                    default:
                        PairingCodeLabel.Text = "?";
                        PairingMessageLabel.Text = "Confirme o pareamento.";
                        break;
                }
                
                // Mostrar modal
                PairingConfirmationModal.IsVisible = true;
                
                System.Diagnostics.Debug.WriteLine("[PAIRING-CONFIRMATION] ✅ Modal de confirmação exibido");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-CONFIRMATION] ❌ Erro ao mostrar modal: {ex.Message}");
            }
        }

        private void HidePairingConfirmationModal()
        {
            try
            {
                PairingConfirmationModal.IsVisible = false;
                _currentPairingRequest = null;
                System.Diagnostics.Debug.WriteLine("[PAIRING-CONFIRMATION] 🙈 Modal de confirmação escondido");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-CONFIRMATION] ❌ Erro ao esconder modal: {ex.Message}");
            }
        }

        private async void OnAcceptPairingClicked(object sender, EventArgs e)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[PAIRING-CONFIRMATION] ✅ Usuário aceitou o pareamento");
                
                if (_currentPairingRequest != null)
                {
                    // Confirmar pareamento
                    _currentPairingRequest.ResponseSource.SetResult(true);
                    
                    // Mostrar feedback
                    AcceptPairingBtn.Text = "⏳ Pareando...";
                    AcceptPairingBtn.IsEnabled = false;
                    RejectPairingBtn.IsEnabled = false;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-CONFIRMATION] ❌ Erro ao aceitar pareamento: {ex.Message}");
                HidePairingConfirmationModal();
            }
        }

        private async void OnRejectPairingClicked(object sender, EventArgs e)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[PAIRING-CONFIRMATION] ❌ Usuário rejeitou o pareamento");
                
                if (_currentPairingRequest != null)
                {
                    // Rejeitar pareamento
                    _currentPairingRequest.ResponseSource.SetResult(false);
                }
                
                HidePairingConfirmationModal();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-CONFIRMATION] ❌ Erro ao rejeitar pareamento: {ex.Message}");
                HidePairingConfirmationModal();
            }
        }

        private async void RefreshDeviceLists()
        {
            try
            {
                // Recarregar listas de dispositivos
                System.Diagnostics.Debug.WriteLine("[PAIRING-CONFIRMATION] 🔄 Atualizando listas de dispositivos...");
                
                // Aqui você pode adicionar lógica para atualizar as listas
                // Por exemplo, verificar quais dispositivos estão agora pareados
                
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PAIRING-CONFIRMATION] ❌ Erro ao atualizar listas: {ex.Message}");
            }
        }

        private async void OnFirstConnectionEstablished(object? sender, BluetoothDevice connectedDevice)
        {
            // Método mantido para compatibilidade, mas a navegação agora é feita pelo ShowWiFiConfig
            System.Diagnostics.Debug.WriteLine($"[FIRST-CONNECTION] 🎉 Primeira conexão estabelecida com {connectedDevice.Name}");
        }

        private async void OnShowWiFiConfig(object? sender, BluetoothDevice connectedDevice)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] 📶 Navegando para configuração WiFi com {connectedDevice.Name}");
                
                // Navegar para a tela de configuração WiFi na UI thread
                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    try
                    {
                        System.Diagnostics.Debug.WriteLine("[WIFI-CONFIG] 📱 Abrindo tela de configuração WiFi...");
                        
                        var wifiConfigPage = new WiFiConfigPage(connectedDevice);
                        await Navigation.PushAsync(wifiConfigPage, true);
                        
                        System.Diagnostics.Debug.WriteLine("[WIFI-CONFIG] ✅ Tela de configuração WiFi aberta!");
                    }
                    catch (Exception navEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] ❌ Erro ao navegar: {navEx.Message}");
                        
                        // Fallback: mostrar alerta simples
                        await DisplayAlert("🎉 ESP32 Conectado!", 
                            $"Conexão estabelecida com {connectedDevice.Name}!\n\nConfigure o WiFi manualmente nas configurações do dispositivo.", 
                            "OK");
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[WIFI-CONFIG] ❌ Erro no evento WiFi config: {ex.Message}");
            }
        }

        private async void OnResetBluetoothClicked(object sender, EventArgs e)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("[RESET-BTN] 🔄 Usuário solicitou reset do Bluetooth");
                
                ResetBluetoothBtn.IsEnabled = false;
                ResetBluetoothBtn.Text = "⏳";
                
                // Mostrar loading
                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    await DisplayAlert("🔄 Resetando", 
                        "Limpando conexões e cache do Bluetooth...", 
                        "OK");
                });
                
                // Executar reset
                await _bluetoothService.ResetBluetoothConnectionAsync();
                
                // Atualizar UI
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    // Limpar listas através do ViewModel
                    if (this.BindingContext is ViewModels.BluetoothDevicesViewModel vm)
                    {
                        vm.DiscoveredDevices.Clear();
                        vm.PairedDevices.Clear();
                    }
                    
                    // Esconder status de scan
                    ScanStatusFrame.IsVisible = false;
                });
                
                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    await DisplayAlert("✅ Reset Completo", 
                        "Bluetooth resetado com sucesso!\nTente buscar dispositivos novamente.", 
                        "OK");
                });
                
                System.Diagnostics.Debug.WriteLine("[RESET-BTN] ✅ Reset finalizado com sucesso");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[RESET-BTN] ❌ Erro durante reset: {ex.Message}");
                
                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    await DisplayAlert("❌ Erro", 
                        $"Falha no reset: {ex.Message}", 
                        "OK");
                });
            }
            finally
            {
                ResetBluetoothBtn.IsEnabled = true;
                ResetBluetoothBtn.Text = "🔄";
            }
        }

        private async Task ShowLoadingIndicator(string message)
        {
            try
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    ScanStatusFrame.IsVisible = true;
                    ScanStatusLabel.Text = message;
                    ScanIndicator.IsVisible = true;
                    ScanIndicator.IsRunning = true;
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[LOADING] Erro ao mostrar indicador: {ex.Message}");
            }
        }

        private async Task HideLoadingIndicator()
        {
            try
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    ScanStatusFrame.IsVisible = false;
                    ScanIndicator.IsVisible = false;
                    ScanIndicator.IsRunning = false;
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[LOADING] Erro ao esconder indicador: {ex.Message}");
            }
        }

    }
}

using FMIAutomation.Services;
using Microsoft.Maui.Controls;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;

namespace FMIAutomation
{
    public partial class MainPage : ContentPage
    {
        private bool isCadastro = false;
        private readonly IAuthService _authService;

        public MainPage(IAuthService authService)
        {
            try
            {
                _authService = authService ?? throw new ArgumentNullException(nameof(authService));
                
                System.Diagnostics.Debug.WriteLine("[MainPage] Iniciando InitializeComponent...");
                InitializeComponent();
                
                System.Diagnostics.Debug.WriteLine("[MainPage] InitializeComponent concluído. Configurando eventos...");
                SetupToggle();
                
                if (EntrarBtn != null)
                {
                    EntrarBtn.Clicked += EntrarBtn_Clicked;
                    System.Diagnostics.Debug.WriteLine("[MainPage] Eventos configurados com sucesso.");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[MainPage] ERRO: EntrarBtn é null após InitializeComponent!");
                }

                // Carregar credenciais salvas se "lembrar-me" estiver ativo
                _ = LoadSavedCredentialsAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[MainPage] Erro na inicialização: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"[MainPage] StackTrace: {ex.StackTrace}");
                throw; // Re-throw para que o erro seja visível
            }
        }		private async void EntrarBtn_Clicked(object? sender, EventArgs e)
		{
			if (isCadastro)
			{
				// Validação dos campos de cadastro
				string nomeCadastro = NomeEntry?.Text?.Trim() ?? string.Empty;
				string emailCadastro = EmailEntry?.Text?.Trim() ?? string.Empty;
				string confirmarEmailCadastro = ConfirmarEmailEntry?.Text?.Trim() ?? string.Empty;
				string telefoneCadastro = TelefoneEntry?.Text?.Trim() ?? string.Empty;
				string senhaCadastro = SenhaEntry?.Text ?? string.Empty;
				string confirmarSenhaCadastro = ConfirmarSenhaEntry?.Text ?? string.Empty;

				// Validação de campos obrigatórios
				if (string.IsNullOrWhiteSpace(nomeCadastro))
				{
					await DisplayAlert("Erro", "Nome é obrigatório.", "OK");
					return;
				}

				if (string.IsNullOrWhiteSpace(emailCadastro))
				{
					await DisplayAlert("Erro", "E-mail é obrigatório.", "OK");
					return;
				}

				if (string.IsNullOrWhiteSpace(confirmarEmailCadastro))
				{
					await DisplayAlert("Erro", "Confirmação de e-mail é obrigatória.", "OK");
					return;
				}

				// Validação se os emails coincidem
				if (emailCadastro != confirmarEmailCadastro)
				{
					await DisplayAlert("Erro", "E-mail e confirmação de e-mail não coincidem.", "OK");
					return;
				}

				if (string.IsNullOrWhiteSpace(senhaCadastro))
				{
					await DisplayAlert("Erro", "Senha é obrigatória.", "OK");
					return;
				}

				if (string.IsNullOrWhiteSpace(confirmarSenhaCadastro))
				{
					await DisplayAlert("Erro", "Confirmação de senha é obrigatória.", "OK");
					return;
				}

				EntrarBtn.IsEnabled = false;
				EntrarBtn.Text = "Cadastrando...";
				try
				{
					// Usar sobrecarga com telefone (pode ser null/empty se não preenchido)
					string? telefoneParaCadastro = string.IsNullOrWhiteSpace(telefoneCadastro) ? null : telefoneCadastro;
					var result = await _authService.RegisterAsync(nomeCadastro, emailCadastro, senhaCadastro, confirmarSenhaCadastro, telefoneParaCadastro);
					
					if (result == null)
					{
						await DisplayAlert("Sucesso", "Cadastro realizado com sucesso! 🎉\n\nVocê já pode fazer login.", "OK");
						ShowLogin();
					}
					else
					{
						await DisplayAlert("Erro", result, "OK");
					}
				}
				catch (Exception ex)
				{
					await DisplayAlert("Erro", $"Falha ao cadastrar: {ex.Message}", "OK");
				}
				finally
				{
					EntrarBtn.IsEnabled = true;
					EntrarBtn.Text = isCadastro ? "CADASTRAR" : "ENTRAR";
				}
				return;
			}

			if (EmailEntry == null || SenhaEntry == null)
			{
				await DisplayAlert("Erro", "Campos de login não encontrados na tela.", "OK");
				return;
			}
			if (_authService == null)
			{
				await DisplayAlert("Erro", "Serviço de autenticação não disponível.", "OK");
				return;
			}
			string email = EmailEntry.Text?.Trim() ?? string.Empty;
			string senha = SenhaEntry.Text ?? string.Empty;
			if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(senha))
			{
				await DisplayAlert("Erro", "Preencha e-mail e senha.", "OK");
				return;
			}

			EntrarBtn.IsEnabled = false;
			EntrarBtn.Text = "Entrando...";
			try
			{
				bool success = await _authService.LoginAsync(email, senha);
				if (success)
				{
					// Salva o tempo de login E o email do usuário
					await Microsoft.Maui.Storage.SecureStorage.SetAsync("login_time", DateTime.UtcNow.Ticks.ToString());
					await Microsoft.Maui.Storage.SecureStorage.SetAsync("user_email", email);
					
					// Gerenciar "Lembrar-me"
					if (LembrarCheck?.IsChecked == true)
					{
						// Salvar credenciais para próximo login
						await Microsoft.Maui.Storage.SecureStorage.SetAsync("saved_email", email);
						await Microsoft.Maui.Storage.SecureStorage.SetAsync("saved_password", senha);
						await Microsoft.Maui.Storage.SecureStorage.SetAsync("remember_me", "true");
						System.Diagnostics.Debug.WriteLine("[LOGIN] Credenciais salvas - Lembrar-me ativo");
					}
					else
					{
						// Remover credenciais salvas se "lembrar-me" não estiver marcado
						Microsoft.Maui.Storage.SecureStorage.Remove("saved_email");
						Microsoft.Maui.Storage.SecureStorage.Remove("saved_password");
						Microsoft.Maui.Storage.SecureStorage.Remove("remember_me");
						System.Diagnostics.Debug.WriteLine("[LOGIN] Credenciais removidas - Lembrar-me desativo");
					}
					
					System.Diagnostics.Debug.WriteLine($"[LOGIN] Email salvo no SecureStorage: '{email}'");
					
					// Inicia o controle de sessão
					await StartUserSessionAsync();
					
					if (Application.Current != null)
					{
						Application.Current.MainPage = new AppShell();
					}
				}
				else
				{
					await DisplayAlert("Erro", "E-mail ou senha inválidos.", "OK");
				}
			}
			catch (Exception ex)
			{
				await DisplayAlert("Erro", $"Falha ao autenticar: {ex.Message}", "OK");
			}
			finally
			{
				EntrarBtn.IsEnabled = true;
				EntrarBtn.Text = isCadastro ? "CADASTRAR" : "ENTRAR";
			}
		}

		private void SetupToggle()
		{
			LoginTab.Clicked += (s, e) => ShowLogin();
			CadastroTab.Clicked += (s, e) => ShowCadastro();
			ShowLogin();
		}

		private void ShowLogin()
		{
			isCadastro = false;
			LoginTab.BackgroundColor = Color.FromArgb("#3B5A7A");
			LoginTab.TextColor = Colors.White;
			CadastroTab.BackgroundColor = Colors.White;
			CadastroTab.TextColor = Color.FromArgb("#3B5A7A");
			EntrarBtn.Text = "ENTRAR";

			// Mostrar apenas campos do login
			NomeEntry.IsVisible = false;
			ConfirmarEmailEntry.IsVisible = false;
			TelefoneEntry.IsVisible = false;
			ConfirmarSenhaEntry.IsVisible = false;
			LembrarStackLayout.IsVisible = true;

			// Limpar apenas campos do cadastro (não limpar email/senha se lembrar-me estiver ativo)
			NomeEntry.Text = string.Empty;
			ConfirmarEmailEntry.Text = string.Empty;
			TelefoneEntry.Text = string.Empty;
			ConfirmarSenhaEntry.Text = string.Empty;
			
			// Só limpar email e senha se "lembrar-me" não estiver marcado
			if (LembrarCheck?.IsChecked != true)
			{
				EmailEntry.Text = string.Empty;
				SenhaEntry.Text = string.Empty;
			}
		}

		private void ShowCadastro()
		{
			isCadastro = true;
			CadastroTab.BackgroundColor = Color.FromArgb("#3B5A7A");
			CadastroTab.TextColor = Colors.White;
			LoginTab.BackgroundColor = Colors.White;
			LoginTab.TextColor = Color.FromArgb("#3B5A7A");
			EntrarBtn.Text = "CADASTRAR";

			// Mostrar campos do cadastro
			NomeEntry.IsVisible = true;
			ConfirmarEmailEntry.IsVisible = true;
			TelefoneEntry.IsVisible = true;
			ConfirmarSenhaEntry.IsVisible = true;
			LembrarStackLayout.IsVisible = false; // Esconder "Lembrar-me a senha"

			// Limpar campos
			EmailEntry.Text = string.Empty;
			SenhaEntry.Text = string.Empty;
		}

		private async Task StartUserSessionAsync()
		{
			try
			{
				// Não bloqueia o login se o SessionService não estiver disponível
				await Task.Delay(50); // Pequeno delay para permitir inicialização
				
				var services = Handler?.MauiContext?.Services ?? Application.Current?.Handler?.MauiContext?.Services;
				var sessionService = services?.GetService<ISessionService>();
				
				if (sessionService != null)
				{
					await sessionService.StartSessionAsync();
					System.Diagnostics.Debug.WriteLine("[MainPage] Sessão de usuário iniciada com sucesso");
				}
				else
				{
					System.Diagnostics.Debug.WriteLine("[MainPage] SessionService não encontrado - continuando sem sessão");
				}
			}
			catch (Exception ex)
			{
				System.Diagnostics.Debug.WriteLine($"[MainPage] Erro ao iniciar sessão (não crítico): {ex.Message}");
			}
		}

		private async Task LoadSavedCredentialsAsync()
		{
			try
			{
				// Verificar se "lembrar-me" estava ativo
				string rememberMe = await Microsoft.Maui.Storage.SecureStorage.GetAsync("remember_me") ?? string.Empty;
				
				if (rememberMe == "true")
				{
					// Carregar credenciais salvas
					string savedEmail = await Microsoft.Maui.Storage.SecureStorage.GetAsync("saved_email") ?? string.Empty;
					string savedPassword = await Microsoft.Maui.Storage.SecureStorage.GetAsync("saved_password") ?? string.Empty;
					
					if (!string.IsNullOrWhiteSpace(savedEmail) && !string.IsNullOrWhiteSpace(savedPassword))
					{
						// Preencher os campos
						EmailEntry.Text = savedEmail;
						SenhaEntry.Text = savedPassword;
						LembrarCheck.IsChecked = true;
						
						System.Diagnostics.Debug.WriteLine($"[MainPage] Credenciais carregadas para: {savedEmail}");
					}
				}
			}
			catch (Exception ex)
			{
				System.Diagnostics.Debug.WriteLine($"[MainPage] Erro ao carregar credenciais salvas: {ex.Message}");
			}
		}
	}
}

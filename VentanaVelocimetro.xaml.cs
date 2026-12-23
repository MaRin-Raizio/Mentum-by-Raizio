using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MentumLauncher
{
	public partial class VentanaVelocimetro : Window
	{
		private MainWindow? _mainWindow;
		private bool _isRunning = false;
		private bool _hasRunOnce = false;
		private CancellationTokenSource? _cts;
		private string _lastPhase = "";

		public VentanaVelocimetro(MainWindow? mainWindow = null)
		{
			InitializeComponent();
			WindowAnimations.EnableFadeIn(this);

			_mainWindow = mainWindow ?? (Application.Current.MainWindow as MainWindow);

			RefreshHistoryList();

			Dial.ResetFull();
			Dial.SetPhase("Listo");
			SetIdleButton();
		}

		private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
		{
			if (e.ButtonState == MouseButtonState.Pressed) DragMove();
		}

		private void BtnMinimize_Click(object sender, RoutedEventArgs e)
		{
			WindowState = WindowState.Minimized;
		}

		private void BtnClose_Click(object sender, RoutedEventArgs e)
		{
			if (_isRunning)
			{
				var confirm = new VentanaMensaje(
					"Test en curso",
					"Hay un test de velocidad ejecutándose. ¿Deseas cancelarlo y cerrar?",
					MensajeTipo.Advertencia,
					mostrarCancelar: true,
					textoAceptar: "Sí, cancelar",
					textoCancelar: "No, continuar");
				confirm.Owner = this;
				confirm.ShowDialog();
				if (!confirm.Confirmado) return;

				_cts?.Cancel();
			}
			Close();
		}

		private async void BtnStart_Click(object sender, RoutedEventArgs e)
		{
			if (_isRunning)
			{
				_cts?.Cancel();
				return;
			}
			await RunTestAsync();
		}

		private async Task RunTestAsync()
		{
			if (_isRunning) return;
			_isRunning = true;
			_cts = new CancellationTokenSource();

			try
			{
				BtnStart.Content = "⏹ Cancelar";
				BtnStart.Style = (Style)FindResource("BtnRed");
				DownResult.Text = "—";
				UpResult.Text = "—";
				PingResult.Text = "—";
				_lastPhase = "";

				Dial.ResetFull();
				Dial.SetPhase("Descarga");
				PhasePoemText.Text = "Trayendo datos del horizonte...";

				var progress = new Progress<SpeedTestProgress>(OnProgress);
				var manager = new SpeedTestManager();
				var result = await manager.RunAsync(progress, _cts.Token);

				if (_cts.Token.IsCancellationRequested)
				{
					Dial.SetPhase("Cancelado");
					PhasePoemText.Text = "A mitad del vuelo, decidiste guardar las alas.";
					return;
				}

				if (result.Error != null)
				{
					Dial.SetPhase("Error");
					PhasePoemText.Text = "El viento no respondió esta vez. Revisa tu conexión.";
					_mainWindow?.AppendLog("❌ Test de velocidad: " + result.Error);
					return;
				}

				_hasRunOnce = true;

				var entry = new SpeedTestEntry
				{
					Timestamp = DateTime.Now,
					DownloadMbps = result.DownloadMbps,
					UploadMbps = result.UploadMbps,
					PingMs = result.PingMs
				};
				SpeedTestHistory.Add(entry);
				RefreshHistoryList();

				DownResult.Text = result.DownloadMbps.ToString("F1");
				UpResult.Text = result.UploadMbps.ToString("F1");
				PingResult.Text = result.PingMs >= 0 ? $"{result.PingMs} ms" : "—";

				Dial.SetPhase("Listo");
				PhasePoemText.Text = "Medición completa. Tu conexión ya tiene nombre y número.";

				_mainWindow?.AppendLog(
					$"✅ Test de velocidad: ↓ {result.DownloadMbps:F1} · ↑ {result.UploadMbps:F1} · {result.PingMs} ms");
			}
			finally
			{
				_isRunning = false;
				_cts?.Dispose();
				_cts = null;
				SetIdleButton();
			}
		}

		private void SetIdleButton()
		{
			BtnStart.Content = _hasRunOnce ? "▶ Volver a probar" : "▶ Iniciar test";
			BtnStart.Style = (Style)FindResource("BtnGreen");
		}

		private void OnProgress(SpeedTestProgress p)
		{
			string newPhase = p.Phase switch
			{
				SpeedTestPhase.Download => "Descarga",
				SpeedTestPhase.Upload => "Subida",
				SpeedTestPhase.Ping => "Ping",
				_ => _lastPhase
			};

			if (newPhase != _lastPhase)
			{
				_lastPhase = newPhase;
				if (newPhase == "Subida")
				{
					Dial.ResetNeedle();
					PhasePoemText.Text = "Enviando tu voz al mundo...";
				}
				else if (newPhase == "Ping")
				{
					PhasePoemText.Text = "Midiendo el pulso del silencio...";
				}
				if (!string.IsNullOrEmpty(newPhase)) Dial.SetPhase(newPhase);
			}

			if (p.CurrentMbps > 0)
				Dial.SetValue(p.CurrentMbps);
		}

		private void RefreshHistoryList()
		{
			HistoryList.Items.Clear();

			try
			{
				var entries = SpeedTestHistory.Load();

				if (entries.Count == 0)
				{
					HistoryList.Items.Add(new TextBlock
					{
						Text = "Sin pruebas aún.\nPresiona «Iniciar test» para comenzar.",
						Foreground = (Brush)FindResource("ThemeTextMuted"),
						FontStyle = FontStyles.Italic,
						FontSize = 11,
						TextWrapping = TextWrapping.Wrap,
						Margin = new Thickness(0, 4, 0, 0)
					});
					BtnClearHistory.IsEnabled = false;
					return;
				}

				BtnClearHistory.IsEnabled = true;

				var culture = CultureInfo.GetCultureInfo("es-MX");

				for (int i = entries.Count - 1; i >= 0; i--)
				{
					var e = entries[i];
					var sp = new StackPanel
					{
						Orientation = Orientation.Horizontal,
						Margin = new Thickness(0, 3, 0, 3)
					};

					sp.Children.Add(new TextBlock
					{
						Text = e.Timestamp.ToString("dd MMM HH:mm", culture),
						FontFamily = new FontFamily("Consolas"),
						FontSize = 10,
						Foreground = (Brush)FindResource("ThemeTextMuted"),
						Width = 110,
						VerticalAlignment = VerticalAlignment.Center
					});

					sp.Children.Add(new TextBlock
					{
						Text = "↓ ",
						FontFamily = new FontFamily("Consolas"),
						FontSize = 11,
						Foreground = (Brush)FindResource("ThemeProgressBlue"),
						VerticalAlignment = VerticalAlignment.Center
					});
					sp.Children.Add(new TextBlock
					{
						Text = e.DownloadMbps.ToString("F1"),
						FontFamily = new FontFamily("Consolas"),
						FontSize = 11,
						FontWeight = FontWeights.SemiBold,
						Foreground = (Brush)FindResource("ThemeProgressBlue"),
						Width = 40,
						VerticalAlignment = VerticalAlignment.Center
					});

					sp.Children.Add(new TextBlock
					{
						Text = "↑ ",
						FontFamily = new FontFamily("Consolas"),
						FontSize = 11,
						Foreground = (Brush)FindResource("ThemeBtnAmberFg"),
						VerticalAlignment = VerticalAlignment.Center,
						Margin = new Thickness(6, 0, 0, 0)
					});
					sp.Children.Add(new TextBlock
					{
						Text = e.UploadMbps.ToString("F1"),
						FontFamily = new FontFamily("Consolas"),
						FontSize = 11,
						FontWeight = FontWeights.SemiBold,
						Foreground = (Brush)FindResource("ThemeBtnAmberFg"),
						Width = 40,
						VerticalAlignment = VerticalAlignment.Center
					});

					sp.Children.Add(new TextBlock
					{
						Text = e.PingMs >= 0 ? $"{e.PingMs} ms" : "—",
						FontFamily = new FontFamily("Consolas"),
						FontSize = 10,
						Foreground = (Brush)FindResource("ThemeTextMuted"),
						VerticalAlignment = VerticalAlignment.Center,
						Margin = new Thickness(6, 0, 0, 0)
					});

					HistoryList.Items.Add(sp);
				}
			}
			catch { }
		}

		private void BtnClearHistory_Click(object sender, RoutedEventArgs e)
		{
			var confirm = new VentanaMensaje(
				"Borrar historial",
				"¿Borrar todo el historial de pruebas de velocidad?",
				MensajeTipo.Advertencia,
				mostrarCancelar: true,
				textoAceptar: "Sí, borrar",
				textoCancelar: "Cancelar");
			confirm.Owner = this;
			confirm.ShowDialog();
			if (!confirm.Confirmado) return;

			SpeedTestHistory.Clear();
			RefreshHistorialListSafe();
		}

		private void RefreshHistorialListSafe()
		{
			RefreshHistoryList();
		}

		protected override void OnClosed(EventArgs e)
		{
			_cts?.Cancel();
			_cts?.Dispose();
			base.OnClosed(e);
		}
	}
}
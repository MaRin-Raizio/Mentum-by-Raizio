using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MentumLauncher
{
    public enum MensajeTipo
    {
        Info,
        Exito,
        Advertencia,
        Error,
        Peligro, // NUEVO
        Despedida
    }

    public partial class VentanaMensaje : Window
    {
        public bool Confirmado { get; private set; } = false;

        public VentanaMensaje(
            string titulo,
            string mensaje,
            MensajeTipo tipo = MensajeTipo.Info,
            bool mostrarCancelar = false,
            string textoAceptar = "Aceptar",
            string textoCancelar = "Cancelar")
        {
            InitializeComponent();

            TitleText.Text = titulo;
            MessageText.Text = mensaje;

            AplicarTipo(tipo);
            ConstruirBotones(mostrarCancelar, textoAceptar, textoCancelar);
        }

        private void AplicarTipo(MensajeTipo tipo)
        {
            Border iconBorder = (Border)BigIcon.Parent;

            switch (tipo)
            {
                case MensajeTipo.Exito:
                    BigIcon.Text = "✅";
                    IconText.Text = "✅";
                    iconBorder.SetResourceReference(Border.BorderBrushProperty, "ThemeBtnGreenBorder");
                    iconBorder.SetResourceReference(Border.BackgroundProperty, "ThemeBtnGreenBg");
                    break;

                case MensajeTipo.Advertencia:
                    BigIcon.Text = "⚠️";
                    IconText.Text = "⚠️";
                    iconBorder.SetResourceReference(Border.BorderBrushProperty, "ThemeBtnAmberBorder");
                    iconBorder.SetResourceReference(Border.BackgroundProperty, "ThemeBtnAmberBg");
                    break;

                case MensajeTipo.Error:
                    BigIcon.Text = "❌";
                    IconText.Text = "❌";
                    iconBorder.SetResourceReference(Border.BorderBrushProperty, "ThemeBtnRedBorder");
                    iconBorder.SetResourceReference(Border.BackgroundProperty, "ThemeBtnRedBg");
                    break;

                case MensajeTipo.Peligro: // NUEVO DISEÑO ROJO
                    BigIcon.Text = "🚨";
                    IconText.Text = "🚨";
                    iconBorder.SetResourceReference(Border.BorderBrushProperty, "ThemeBtnRedBorder");
                    iconBorder.SetResourceReference(Border.BackgroundProperty, "ThemeBtnRedBg");
                    break;

                case MensajeTipo.Despedida:
                    BigIcon.Text = "💙";
                    IconText.Text = "💙";
                    iconBorder.SetResourceReference(Border.BorderBrushProperty, "ThemeLogoBorder");
                    iconBorder.SetResourceReference(Border.BackgroundProperty, "ThemeLogoBg");
                    break;

                default: // Info
                    BigIcon.Text = "ℹ";
                    IconText.Text = "ℹ";
                    iconBorder.SetResourceReference(Border.BorderBrushProperty, "ThemeLogoBorder");
                    iconBorder.SetResourceReference(Border.BackgroundProperty, "ThemeLogoBg");
                    break;
            }
        }

        private void ConstruirBotones(bool mostrarCancelar, string textoAceptar, string textoCancelar)
        {
            if (mostrarCancelar)
            {
                var btnSi = new Button
                {
                    Content = textoAceptar,
                    Style = (Style)FindResource("BtnGreen"),
                    Margin = new Thickness(0, 0, 8, 0)
                };
                btnSi.Click += (s, e) => { Confirmado = true; this.Close(); };
                ButtonPanel.Children.Add(btnSi);

                var btnNo = new Button
                {
                    Content = textoCancelar,
                    Style = (Style)FindResource("BtnNeutral")
                };
                btnNo.Click += (s, e) => { Confirmado = false; this.Close(); };
                ButtonPanel.Children.Add(btnNo);
            }
            else
            {
                var btnOk = new Button
                {
                    Content = textoAceptar,
                    Style = (Style)FindResource("BtnGreen")
                };
                btnOk.Click += (s, e) => this.Close();
                ButtonPanel.Children.Add(btnOk);
            }
        }

        public static bool Mostrar(
            string titulo,
            string mensaje,
            MensajeTipo tipo = MensajeTipo.Info,
            bool pregunta = false,
            string textoAceptar = "Aceptar",
            string textoCancelar = "Cancelar")
        {
            var ventana = new VentanaMensaje(titulo, mensaje, tipo, pregunta, textoAceptar, textoCancelar);
            ventana.ShowDialog();
            return ventana.Confirmado;
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                this.DragMove();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Confirmado = false;
            this.Close();
        }
    }
}
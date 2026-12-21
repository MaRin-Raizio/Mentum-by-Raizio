using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace MentumLauncher
{
    public static class WindowAnimations
    {
        /// <summary>
        /// Aplica un fade-in suave (200 ms) al cargar la ventana.
        /// Llamar en el constructor, después de InitializeComponent().
        /// </summary>
        public static void EnableFadeIn(Window window, int durationMs = 200)
        {
            window.Opacity = 0;
            window.Loaded += (s, e) =>
            {
                var anim = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(durationMs))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                window.BeginAnimation(Window.OpacityProperty, anim);
            };
        }
    }
}
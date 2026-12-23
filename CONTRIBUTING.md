# Cómo contribuir a Mentum

¡Gracias por querer ayudar! Mentum es un proyecto personal y de código abierto; cualquier reporte, idea o mejora es bienvenida.

## 🐛 Reportar un bug

1. Revisa primero los [issues abiertos](../../issues) para no duplicar.
2. Abre un issue usando la plantilla **Bug report**.
3. Incluye:
   - Versión de Mentum (visible en la barra de título o en `AssemblyInfo.cs`).
   - Versión de Windows y arquitectura (64 bits).
   - Pasos exactos para reproducirlo.
   - Qué esperabas vs. qué pasó.
   - Si es posible, el archivo `crash.log` de `%AppData%\Mentum\` o una captura.

## 💡 Sugerir una función

Abre un issue con la plantilla **Feature request** describiendo:
- El problema o necesidad que resuelve.
- Cómo te imaginas que se use dentro de Mentum.
- Si aplica, qué herramientas de Windows o comandos usaría por debajo.

## 🛠 Enviar código (Pull Request)

1. Haz un fork del repositorio.
2. Crea una rama: `git checkout -b feature/mi-mejora` o `fix/mi-correccion`.
3. Respeta el estilo del proyecto:
   - C# con WPF (.NET 10, Windows).
   - Nombres de clases y ventanas en español: `VentanaXxx`, `ThemeXxx`, `BtnXxx_Click`.
   - Colores y estilos vía `{DynamicResource Theme...}` — no colores hardcodeados en controles nuevos.
   - Iconos nuevos, preferentemente desde Twemoji (`Resources/Icons/Icons.xaml`).
4. Prueba la app en los 3 temas (Oscuro, Claro y Navideño) antes de enviar.
5. Explica en el PR qué cambia y cómo lo probaste.

## 📜 Licencia

Al contribuir aceptas que tus aportes se distribuyan bajo la licencia **MIT** del proyecto.
# Changelog de Mentum

Todos los cambios notables de Mentum se documentan aquí.
El formato sigue el espíritu de [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/)
y el proyecto usa nombres temáticos para sus versiones.

---

## [2.6.0] — El Pulso
*El latido de la red y los discos, ahora con vida y color en cada rincón.*

### Añadido
- **Velocímetro de red** en ventana propia (`VentanaVelocimetro`) con dial semicircular animado (`VelocimetroControl`):
  - Descarga, subida y ping (~25 s totales, 4 conexiones en paralelo, 2 s de warmup).
  - Escala dinámica: 100 → 500 → 1000 Mbps.
  - Cambio de color por fase: azul (descarga) y dorado (subida).
  - Frases poéticas dinámicas según la etapa del test.
  - Confirmación al cerrar si hay un test en curso.
- **Historial de pruebas** integrado a la derecha del dial (últimas 50 entradas, persistido en `%AppData%\Mentum\speed-history.json`), con opción de borrar todo.
- **Salud de discos (SMART)** en *Información del sistema*: tipo (SSD/HDD), modelo, estado, capacidad, temperatura, desgaste y horas encendidas.
- **Iconos Twemoji vectoriales a color**: 33 iconos SVG convertidos a `DrawingImage` en `Resources/Icons/Icons.xaml`, registrados globalmente en `App.xaml` y aplicados en todas las ventanas.
- **Botón directo “Probar velocidad de red”** en la ventana principal (sección *Disco y rendimiento*).
- Resumen del último test de velocidad en la tarjeta de red de *Información del sistema*.

### Cambiado
- `VentanaInfoSistema` ahora abre `VentanaVelocimetro` en lugar de ejecutar el test inline.
- El botón de velocidad en `MainWindow` y `VentanaInfoSistema` usa el icono Twemoji de auto de carreras.
- Se eliminaron las etiquetas “nuevo” de botones heredados de 2.5.0; solo permanece en lo nuevo de 2.6.0.
- Altura de `MainWindow` aumentada de 750 a 830 px (y `MinHeight` a 790) para mantener visible la firma.
- `VentanaInfoSistema` ampliada a 860×780 para acomodar la sección SMART.
- `VentanaDesinstalador`, `VentanaMensaje`, `VentanaStartup`, `VentanaAvanzada` y `VentanaChangelog` actualizadas al nuevo sistema de iconos e imágenes dinámicas (`TxtUninstallLabel`, `ImgThemeToggle`, `BigIconImage`, etc.).
- `UpdateChecker` y `MainWindow` usan ya la versión 2.6.0 y mensajes renovados sin referencias a “El Yunque”.

### Corregido
- **Bloqueo de botones** en `MainWindow`: nueva gestión de operaciones con `TryBeginOperation()` / `EndOperation()` que envuelve cada handler completo.
  - Los botones se deshabilitan antes de `EnsureRestorePointAsync` (fin de la ventana de 5–30 s clicable).
  - `RunCommand` y `RunPowerShell` ya no reactivan botones entre pasos de operaciones multi-comando.
  - Todos los handlers (incluidos RAM, historial, accesos directos y Defender) quedan protegidos contra doble clic.
- Eliminada la duplicación de lógica de test de velocidad que vivía en `VentanaInfoSistema.xaml.cs`.
- Corregidas las rutas de iconos y estilos tras migrar a Twemoji en todas las ventanas.

---

## [2.5.1] — El Trineo
*Diciembre llama a la puerta. Mentum se viste para la ocasión.*

- Nuevo **tema navideño** (verde pino, rojo Santa y dorado) sumado al ciclo Oscuro → Claro → Navideño.
- **Carillón navideño** sintetizado en memoria (`ChristmasChime`) con tres campanadas ascendentes, sin assets externos.
- Tooltip del botón de tema con estado actual y siguiente; nombre del tema visible en la barra de título.
- Botones **Copiar** y **Refrescar** en *Información del sistema*.
- **Fade-in** de 200 ms en ventanas secundarias (excepto `VentanaMensaje`).
- **Reloj de operación** en `VentanaDesinstalador`.
- Tooltips completos en todos los botones de todas las ventanas.
- Versión centralizada mediante `AssemblyInfo.cs` + `UpdateChecker.GetInformationalVersion()`.
- Limpieza automática de `crash*.log` con más de 30 días al iniciar.
- Fix del texto de versión en `VentanaAvanzada` (había quedado en `v2.4.1`).

---

## [2.5.0] — El Filo
*El acero fue forjado. El filo comienza a cumplir su propósito.*

- Sistema de **temas dinámicos** (Oscuro y Claro).
- **Puntos de restauración automáticos** antes de operaciones críticas.
- Comprobación inteligente de **actualizaciones** desde GitHub.
- **Notificaciones nativas** de Windows.
- Nuevo **desinstalador inteligente** de apps UWP con categorías y lista blanca.
- **Liberador de memoria RAM**.
- **Eliminación integrada de Windows.old**.
- Limpieza profunda ampliada y mejoras de estabilidad/arquitectura.

---

## [2.4.1] — El Temple
*Mayor estabilidad, diagnósticos más precisos y recuperación ante errores.*

- Reparación de red con diagnósticos detallados.
- Prueba de velocidad de 10 s con múltiples conexiones.
- **Manejador global de errores** con `crash.log` en `%AppData%\Mentum`.
- Rotación automática de registros y avisos más claros ante fallos.

---

## [2.4.0] — El Yunque
*Herramientas avanzadas renovadas y nuevas funciones de seguridad.*

- **Herramientas avanzadas** reescritas: +60 comandos por categoría con buscador en vivo y ejecución no bloqueante.
- Nuevo botón para verificar **Windows Defender y Firewall** (detecta antivirus de terceros y restos).
- **Reporte de batería** con un clic.
- Historial de versiones integrado en la app (`VentanaChangelog`).

---

## [2.3.1] — Camino de la Forja
- Reparación de accesos directos más robusta (manejo de permisos).
- Velocidad de red en Windows 10 migrada de `PerformanceCounter` a `NetworkInterface`.
- **Programas de inicio** como ventana completa y reversible.
- Aviso de reinicio pendiente en SFC/DISM/CHKDSK y programación de CHKDSK.
- Chequeo rápido de conexión antes del test de velocidad.
- Botón “Probar velocidad” con Cloudflare + respaldo OVH.
- Tema claro suavizado (crema cálido).

---

## [2.3.0] — Luz y precisión
- Tema claro/oscuro persistido en el registro de Windows.
- Nueva sección **Seguridad y privacidad**: limpiar historial, reparar accesos directos y programas de inicio.
- Velocidad de red en tiempo real con cambio KB/s ↔ MB/s.
- Fix crítico de vaciado de papelera en limpieza profunda.
- Correcciones de alineación en barra de progreso, log y pie.

---

## [2.2.0] — Corte de precisión
- Limpieza profunda en 8 etapas (cleanmgr, Windows Update, Temp, Prefetch, papelera, miniaturas…).
- Botón **Cancelar** operación en curso.
- **Exportar log** a `.txt` en el escritorio.
- Indicador de tiempo transcurrido y tooltips descriptivos.
- Confirmaciones antes de CHKDSK, limpieza profunda y mantenimiento completo.
- Opciones avanzadas sin duplicados y scrollbar personalizado.

---

## [2.1.0] — Horizonte Armónico
- Versiones aisladas en `AssemblyInfo.cs` y fix de comparación de versiones.
- Nuevo diseño de ventana principal, avanzada e información del sistema.
- Ventanas emergentes armonizadas y botones bloqueados durante ejecuciones.
- Fix de congelamiento al ejecutar `sfc /scannow`.
- Barra de progreso verde/roja según resultado.
- Alertas de fin de ejecución: sonido, restauración de ventana y parpadeo en barra de tareas.

---

## [2.0.0] — Instalador y portable
- Salto del `.bat` a aplicación WPF.
- Primer **instalador** y **versión portable**.
- Botones claros, información del sistema y avanzadas en ventanas separadas.
- Registro de acciones en tiempo real y barra de progreso.
- Firma con TikTok y Ko-fi.

---

## [1.2.4] — Primer Launcher en .exe
- Nace el nombre **Mentum** (de *mantenimiento* y el sufijo latino *-mentum*).
- Primer `.exe` oficial con permisos de administrador e icono verde.
- Menú compactado de 12 a 9 opciones agrupando tareas redundantes.
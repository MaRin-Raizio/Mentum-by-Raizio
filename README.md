<div align="center">

<img src="docs/logo.png" width="110" alt="Mentum Logo" />

# Mentum Launcher

**El pulso de tu sistema, con color y precisión.**

[![Versión](https://img.shields.io/badge/versi%C3%B3n-2.6.0%20%C2%B7%20El%20Pulso-1f6feb?style=for-the-badge)](https://github.com/MaRin-Raizio/Mentum-by-Raizio/releases)
[![Plataforma](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/MaRin-Raizio/Mentum-by-Raizio/releases)
[![.NET](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Licencia](https://img.shields.io/badge/Licencia-MIT-2ea44f?style=for-the-badge)](LICENSE.txt)

<img src="docs/preview-main.png" width="780" alt="Ventana principal de Mentum 2.6.0" />

</div>

---

<details>
<summary><b>📑 Tabla de contenidos</b></summary>

- [¿Qué es Mentum?](#-qué-es-mentum)
- [Vista previa](#-vista-previa)
- [Características principales](#-características-principales)
- [Novedades de 2.6.0 — El Pulso](#-novedades-de-260--el-pulso)
- [Descarga e instalación](#-descarga-e-instalación)
- [Temas e interfaz](#-temas-e-interfaz)
- [Filosofía del proyecto](#-filosofía-del-proyecto)
- [Apoyar el proyecto](#-apoyar-el-proyecto)
- [Licencia](#-licencia)

</details>

---

## ✨ ¿Qué es Mentum?

**Mentum** es una aplicación de escritorio para **Windows 10 y Windows 11 (64 bits)** que reúne en un solo lugar las herramientas esenciales para reparar, limpiar, diagnosticar y optimizar tu sistema.

Nació de la idea de mantener las cosas vivas y funcionando: *manus* (mano) + *tenere* (sostener), y del sufijo latino *-mentum* (acción, efecto o proceso).

- **Sin instaladores basura ni menús rebuscados:** una ventana clara, acciones directas y confirmaciones cuando algo puede ser delicado.
- **Todo en español**, pensado para usuarios reales y técnicos por igual.
- **Código abierto (MIT)** y sin telemetría ni envío de datos a servidores externos.

---

## 🖼 Vista previa

| Velocímetro de red | Información y salud SMART |
|---|---|
| <img src="docs/preview-velocimetro.png" width="420" alt="Test de velocidad" /> | <img src="docs/preview-info.png" width="420" alt="Información del sistema y SMART" /> |

---

## ⚡ Características principales

| Módulo | Qué hace |
|---|---|
| 🛠 **Reparación del sistema** | SFC, DISM CheckHealth, ScanHealth y RestoreHealth; reparación de red (IP, DNS, Winsock, TCP/IP). |
| 💾 **Disco y rendimiento** | CHKDSK, desfragmentación/TRIM, limpieza de temporales (`cleanmgr`), limpieza profunda (Windows Update, Temp, Prefetch, papelera, miniaturas, `Windows.old`), liberación de RAM. |
| 🏎 **Velocímetro de red** | Test de descarga, subida y ping (~25 s, 4 conexiones en paralelo, 2 s de calentamiento). Dial animado con cambio de color azul/dorado y escala dinámica hasta 1000 Mbps. |
| 📊 **Historial de velocidad** | Guarda las últimas 50 pruebas (fecha, ↓, ↑, ping) en `%AppData%\Mentum\speed-history.json`. |
| 💽 **Salud de discos (SMART)** | Detecta SSD/HDD, estado de salud, capacidad, temperatura, desgaste y horas encendidas desde *Información del sistema*. |
| 📦 **Gestor de apps** | Desinstalador inteligente de apps UWP de la Microsoft Store con categorías, modo avanzado y lista blanca de protección. |
| 🔒 **Seguridad y privacidad** | Limpieza de historial y Jump Lists, reparación de accesos directos rotos, gestor de programas de inicio, verificación de Defender/Firewall y reporte de batería. |
| ⚙ **Herramientas avanzadas** | Más de 60 comandos del sistema organizados por categoría con buscador en vivo y ejecución no bloqueante. |
| 🛡 **Red de seguridad** | Puntos de restauración automáticos antes de operaciones críticas, confirmaciones en tareas destructivas y registro de acciones exportable a `.txt`. |

---

## 🎨 Temas e interfaz

- **3 temas dinámicos:** Oscuro, Claro y **Navideño** (con carillón sintetizado y detalles dorados/rojo Santa). El botón de tema muestra en el tooltip el tema actual y el siguiente.
- **Iconos vectoriales a color (Twemoji):** 33 iconos SVG embebidos como recursos XAML (`DrawingImage`) — nítidos a cualquier DPI y compatibles con los 3 temas.
- **Fade-in suave** en ventanas secundarias y tooltips completos en todos los controles.
- **Bloqueo de operaciones:** no puedes lanzar dos tareas a la vez ni hacer doble clic accidental durante una operación.

---

## 🚀 Novedades de 2.6.0 — El Pulso

- **Velocímetro de red** con aguja animada, escala dinámica y frases que acompañan cada fase del test.
- **Test de subida + ping** junto al de descarga, y **historial integrado** de 50 pruebas.
- **Salud de discos (SMART)** en *Información del sistema*.
- **Rediseño visual completo** con iconos Twemoji a color en todas las ventanas.
- **Fix del bloqueo de botones** mediante ciclo de vida de operaciones (`TryBeginOperation` / `EndOperation`).
- Botón directo **Probar velocidad de red** en la ventana principal y ajuste de altura de la ventana.

👉 Consulta el historial completo en [`CHANGELOG.md`](CHANGELOG.md) o dentro de la propia app (botón 📜 en la barra de título).

---

## 📥 Descarga e instalación

1. Entra a **[Releases](https://github.com/MaRin-Raizio/Mentum-by-Raizio/releases/latest)**.
2. Descarga el **instalador** o la **versión portable** de la última versión estable.
3. Requisitos:
   - Windows 10 o Windows 11 (64 bits).
   - [.NET 10.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (si usas la versión portable/framework-dependent).
4. Ejecuta Mentum como **administrador** cuando vayas a usar SFC, DISM, CHKDSK, reparación de red o desinstalación de apps.

> ¿Primera vez? Abre Mentum → prueba **Información del sistema** y el **Velocímetro de red** sin tocar nada crítico. Cuando quieras una pasada completa, usa **Mantenimiento completo del sistema**.

---

## 💙 Filosofía del proyecto

> *Mentum nació en un momento raro de mi vida, cuando no podía ejercer mi carrera y los recursos eran pocos. En estas líneas de código encontré un refugio, y hoy te llegan convertidas en algo que puedes usar. No puedo cambiar el mundo, pero puedo dejar esta chispa: el recordatorio de que incluso lo pequeño importa.*
>
> — **MaRin Raizio**

---

## ☕ Apoyar el proyecto

Mentum es gratuito y de código abierto. Si te sirve y quieres apoyar su desarrollo:

- 🎬 TikTok: [@MaRin_Raizio](https://www.tiktok.com/@MaRin_Raizio)
- ☕ Ko-fi: [ko-fi.com/marin_raizio](https://ko-fi.com/marin_raizio)
- ⭐ Dale una estrella al repo o comparte el proyecto con quien esté batallando con su PC.

---

## 📄 Licencia

Distribuido bajo **MIT License**. Consulta el archivo [`LICENSE.txt`](LICENSE.txt) para más detalles.
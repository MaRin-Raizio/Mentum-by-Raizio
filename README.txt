================================================================================
                                MENTUM 2.6.0
                                 "El Pulso"
================================================================================

Mentum es una herramienta de mantenimiento, diagnóstico, limpieza y
optimización para Windows 10 y Windows 11 (64 bits). Reúne en una sola
aplicación de escritorio las utilidades esenciales del sistema, con una
interfaz clara, temas visuales y herramientas avanzadas pensadas para
cualquier usuario.


--------------------------------------------------------------------------------
FILOSOFÍA DEL PROYECTO
--------------------------------------------------------------------------------

El nombre Mentum proviene de la raíz latina del sufijo "-mentum" (acción,
efecto o proceso) y de la palabra mantenimiento (manus = mano, tenere =
sostener): la idea de mantener las cosas vivas y funcionando.

Este proyecto es mi regalo para el mundo. Nació en un momento personal
difícil, cuando no podía ejercer mi carrera y los recursos eran escasos.
Encontré refugio en estas líneas de código y hoy se transforman en una
herramienta compartida. No puedo cambiar el mundo, pero puedo dejar esta
chispa: el recordatorio de que incluso lo pequeño importa.

— MaRin Raizio


--------------------------------------------------------------------------------
REQUISITOS
--------------------------------------------------------------------------------

• Windows 10 o Windows 11 (64 bits).
• .NET 10.0 Desktop Runtime (Windows Desktop).
• Permisos de administrador para las operaciones que modifican el sistema
  (SFC, DISM, CHKDSK, reparación de red, desinstalación, etc.).
• Conexión a internet únicamente para el test de velocidad y la búsqueda de
  actualizaciones.


--------------------------------------------------------------------------------
NOVEDADES PRINCIPALES DE 2.6.0 — EL PULSO
--------------------------------------------------------------------------------

• Velocímetro de red:
  - Nuevo test de velocidad con dial semicircular animado.
  - Mide descarga, subida y ping (~25 segundos, 4 conexiones en paralelo,
    2 segundos de calentamiento para resultados reales).
  - Escala dinámica automática: 100, 500 o 1000 Mbps según tu conexión.
  - Aguja y arco que cambian de azul (descarga) a dorado (subida).
  - Frases que acompañan cada etapa del test.
  - Historial integrado de las últimas 50 pruebas (guardado en AppData).

• Salud de discos (SMART):
  - Nueva sección en Información del sistema.
  - Muestra tipo (SSD/HDD), modelo, estado de salud, capacidad,
    temperatura, desgaste y horas encendidas cuando el disco lo reporta.

• Iconos vectoriales a color (Twemoji):
  - 33 iconos SVG convertidos a XAML (DrawingImage).
  - Reemplazan los antiguos emojis monocromos en todos los botones y
    ventanas.
  - Nítidos a cualquier escala, sin dependencias externas y compatibles
    con los 3 temas (Oscuro, Claro y Navideño).

• Estabilidad y control:
  - Corregido el bloqueo de botones: ninguna operación puede lanzarse dos
    veces ni mientras se crea un punto de restauración.
  - Nuevo ciclo de vida de operaciones (TryBeginOperation / EndOperation).


--------------------------------------------------------------------------------
FUNCIONES DE MENTUM
--------------------------------------------------------------------------------

► REPARACIÓN DEL SISTEMA
  • Reparación rápida: ejecuta SFC y DISM CheckHealth.
  • Escaneo profundo DISM: analiza la imagen de Windows con ScanHealth.
  • Restaurar imagen Windows: DISM RestoreHealth.
  • Reparar configuración de red: resetea IP, DNS, Winsock y TCP/IP.

► DISCO Y RENDIMIENTO
  • Revisar disco (CHKDSK): comprueba y repara errores en C:.
  • Optimizar disco: desfragmenta HDD o ejecuta TRIM en SSD.
  • Limpiar archivos temporales: cleanmgr.
  • Información del sistema: CPU, RAM, red en tiempo real, discos, salud
    SMART, detalles de hardware y test de velocidad.
  • Limpieza profunda: caché de Windows Update, Temp, Prefetch, papelera,
    miniaturas y Windows.old.
  • Quitar apps preinstaladas: gestor de apps de la Microsoft Store con
    categorías y lista blanca de protección.
  • Liberar memoria RAM: vacía la memoria en espera para aliviar el sistema.
  • Eliminar Windows.old: libera decenas de GB de la instalación anterior.
  • Probar velocidad de red: abre el velocímetro de red (descarga, subida,
    ping e historial).

► MANTENIMIENTO COMPLETO
  Ejecuta en secuencia: SFC, DISM RestoreHealth, CHKDSK, desfragmentación,
  limpieza de historial, reparación de accesos directos y eliminación de
  Windows.old.

► HERRAMIENTAS Y SALIDA
  • Herramientas avanzadas: más de 60 comandos organizados por categoría
    con buscador en vivo.
  • Salir de Mentum.

► SEGURIDAD Y PRIVACIDAD
  • Limpiar historial: archivos recientes, rutas escritas, búsquedas del
    Explorador, portapapeles y Jump Lists.
  • Reparar accesos directos: elimina accesos directos rotos.
  • Programas de inicio: administra lo que arranca con Windows (reversible).
  • Verificar Defender y Firewall: revisa protección en tiempo real,
    antivirus de terceros y perfiles del firewall.
  • Reporte de batería: genera y abre el informe de batería (equipos
    portátiles).

► EXTRAS
  • Temas dinámicos: Oscuro, Claro y Navideño (con carillón y animación).
  • Puntos de restauración automáticos antes de operaciones críticas.
  • Comprobación inteligente de actualizaciones desde GitHub.
  • Notificaciones nativas de Windows.
  • Manejo global de errores con registro en crash.log.
  • Exportación del registro de acciones a .txt.
  • Atajos/tooltips descriptivos en toda la interfaz.


--------------------------------------------------------------------------------
HISTORIAL DE VERSIONES (RESUMEN)
--------------------------------------------------------------------------------

• v2.6.0 — El Pulso
  Velocímetro de red, test de subida y ping, historial, salud SMART,
  iconos Twemoji a color, bloqueo de botones corregido.

• v2.5.1 — El Trineo
  Tema navideño, carillón sintetizado, copiar/refrescar en InfoSistema,
  reloj en desinstalador, fade-in, tooltips completos, limpieza de
  crash logs antiguos.

• v2.5.0 — El Filo
  Temas dinámicos, puntos de restauración automáticos, actualizaciones
  inteligentes, notificaciones nativas, desinstalador inteligente,
  liberador de RAM, eliminación de Windows.old.

• v2.4.1 — El Temple
  Estabilidad, diagnósticos de red, manejador global de errores y
  rotación de crash.log.

• v2.4.0 — El Yunque
  Herramientas avanzadas renovadas, verificación de Defender/Firewall
  y reporte de batería.

• v2.3.x — Camino de la Forja / Luz y precisión
  Ventana de programas de inicio, tema claro suavizado, historial,
  correcciones de escaneo y prueba de velocidad inicial.

• v2.2.0 — Corte de precisión
  Limpieza profunda en 8 etapas, cancelación de operaciones, exportar log,
  tooltips y confirmaciones.

• v2.1.0 — Horizonte Armónico
  Rediseño de ventanas, barra de progreso a color, alertas al finalizar.

• v2.0.0 — Instalador y portable
  Primera versión oficial en WPF con instalador y versión portable.

• v1.2.4 — Primer Launcher en .exe
  Nace el nombre Mentum y el primer ejecutable con permisos de admin.


--------------------------------------------------------------------------------
CÓDIGO ABIERTO Y APOYO
--------------------------------------------------------------------------------

Repositorio oficial:
  https://github.com/MaRin-Raizio/Mentum-by-Raizio

TikTok:
  @MaRin_Raizio

Ko-fi (apoyo opcional al proyecto):
  https://ko-fi.com/marin_raizio

Licencia: GNU General Public License (GPL).
El código fuente completo está disponible para revisarlo, estudiarlo y
mejorarlo.


--------------------------------------------------------------------------------
NOTAS FINALES
--------------------------------------------------------------------------------

Mentum no es perfecto. Es el esfuerzo de alguien que cree que incluso las
cosas pequeñas importan. Cada versión es un intento de dejar algo un poco
mejor que como lo encontró.

Gracias por creer.

— MaRin Raizio
   Hecho con código y corazón
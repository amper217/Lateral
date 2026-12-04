# Plan: Lateral, la barra lateral pública

## Para la sesión que lo implementa (léelo primero)
- Lo primero: copia este plan a `C:\dev\Lateral\PLAN.md`, haz `git init` y trabaja por fases. Cada fase se compila y se prueba antes de seguir.
- **C# 5:** nada de `?.`, `$""` ni `nameof`. Se compila con `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` y las DLL de WPF, como `C:\dev\mascota\compilar.ps1`.
- **No toques nada de la barra actual:**
  - ni `C:\dev\barra-juegos`;
  - ni la barra que está corriendo (`BarraJuegos.exe`);
  - ni Muelle: nunca lo abras desde Claude.
- **AppData no sirve para probar:** la app de Claude virtualiza AppData y HKCU. Prueba solo en carpetas de `C:\dev` o del scratchpad. Iniciar con Windows y el instalador los prueba el usuario desde su PowerShell.
- **El usuario aprueba todo lo externo:**
  - `gh repo create`, push y Release, solo cuando diga "súbela";
  - nunca leas ni copies `%USERPROFILE%\.pixbeast\firma_privada.xml`;
  - sin datos personales en el repo.
- **Cómo se trabaja:** lo implementas, lo pruebas sin ventanas, el usuario lo prueba con `Lateral_nueva.exe` y dice "súbela". Respuestas en español.

## Contexto
`C:\dev\barra-juegos\BarraJuegos.cs` es una barra vertical (C# 5 + WPF, 389 líneas) en el borde derecho. Se esconde a una franja de 9 px, tiene borde RGB/GX y se oculta con juegos en pantalla completa. El usuario la quiere publicar gratis en GitHub, pero hoy solo sirve para él:
- se configura editando `barra.txt` a mano;
- usa rutas fijas de `C:\dev`;
- los íconos son PNG hechos a mano;
- solo funciona a la derecha del monitor principal;
- no tiene Ajustes, ni instalador, ni idioma inglés.

**Decisiones del usuario:**
- Nombre: **Lateral**. `amper217/Lateral` está libre en GitHub.
- Será un lanzador general, con varios estilos.
- Incluye ventana de Ajustes y agregar apps arrastrando.
- Idioma español e inglés.
- Se instala igual que Pixbeast: instalador de un clic y "Actualizar solo" firmado.

Muelle sirve de referencia (`C:\dev\muelle-src`): ajustes en vivo sin botón Aplicar, íconos sacados del .exe y guardados en caché, eventos en lugar de sondeo, y arrastrar para agregar o reordenar.

## Dónde vive
- Repo nuevo **`C:\dev\Lateral`** con historial limpio. Se compila con el mismo `csc` de .NET Framework que Pixbeast. No necesita nada más.
- `C:\dev\barra-juegos` no se toca: tu barra actual sigue funcionando hasta que migres.
- Archivos del repo:
  - `Lateral.cs`: la barra.
  - `Ajustes.cs`: el modelo, guardar y la ventana.
  - `Iconos.cs`: sacar íconos y su caché.
  - `Textos.cs`: español e inglés.
  - `Actualizador.cs`: copiado de `C:\dev\mascota\Mascota.cs` (clase `Actualizador`, Repo = `amper217/Lateral`).
  - `Instalador.cs`: adaptado de `C:\dev\mascota\Instalador.cs`.
  - `compilar.ps1` y `empaquetar.ps1`: adaptados de Pixbeast.
  - `herramientas\firmar_release.ps1`: copia.
  - `README.md`, `README.en.md`, `LICENSE` (MIT) y `docs\capturas\`.
- Los datos van junto al .exe, igual que Pixbeast (`%LOCALAPPDATA%\Lateral` al instalar):
  - `lateral.txt` (apps), `ajustes.txt` e `iconos\` (caché PNG).
  - Se guardan sin riesgo de perderlos: archivo temporal, luego renombrar, con `.bak`.
  - Si una línea viene mal, se ignora y se usa el valor por defecto.

## 1. Agregar y ordenar apps
- **Arrastrar:** sueltas un .exe, .lnk, .url, carpeta o archivo sobre la barra (o sobre su franja escondida) y se abre sola. Se agrega donde lo soltaste.
- **Íconos automáticos:**
  - .lnk: se resuelve a qué apunta.
  - .url de Steam o Epic: se lee su `IconFile=`.
  - Lo demás usa `IShellItemImageFactory` a 256 px, y si falla, `SHGetFileInfo`.
  - Se guardan una vez como PNG en `iconos\`. Al arrancar no se le pregunta nada a Windows (como la caché de Muelle).
- **Clic derecho en un ícono:** Abrir, Abrir como administrador, Abrir ubicación, Cambiar nombre, Cambiar ícono… (PNG, ICO o EXE), Agregar separador, Quitar.
- **Clic derecho en un espacio vacío:** Agregar app… (se abre en la carpeta del menú Inicio), Agregar separador, Ajustes, Esconder/Fijar y Salir.
- **Reordenar:** arrastras un ícono dentro de la barra y los demás se recorren.
- **Primera vez:** la barra sale abierta con un recuadro "+ Suelta aquí tus apps" y un botón **Agregar app**.
- **Importar:** "Importar barra.txt…" en Ajustes trae tu configuración actual con tus íconos.
- Si una app ya no existe, se ve atenuada. Al darle clic te ofrece quitarla.

## 2. Ventana de Ajustes (se aplica en vivo)
- **Cómo se abre:** clic derecho > Ajustes, o abrir Lateral otra vez desde el menú Inicio. La instancia que ya corre recibe un evento con nombre (`Local\LateralAjustes`), igual que `Local\MascotaPixelCerrar` en Pixbeast.
- **Diseño:** ventana WPF oscura con secciones Apariencia, Comportamiento, Apps y General. Cada cambio se guarda y se aplica al momento, sin botón Aplicar.
- **Apariencia:**
  - Estilo, con miniaturas: Gamer RGB (arcoíris que corre), Gamer GX (rojo), Neón con tu color, Oscuro sobrio, Claro y Cristal (translúcido).
  - Forma: en punta (la de hoy), redondeada o recta.
  - Color de acento, velocidad del arcoíris, opacidad, tamaño de íconos (32–72), zoom al pasar el mouse y nombres (al pasar el mouse, siempre o nunca).
- **Comportamiento:**
  - Lado: derecha o izquierda.
  - Monitor: principal, cualquier otro o el del mouse.
  - Altura: centrada, arriba o abajo.
  - Esconderse: siempre visible o se esconde sola, con retraso para mostrar (evita abrirla sin querer) y retraso para esconder.
  - Ocultarse con juegos y videos en pantalla completa.
- **General:**
  - Idioma: automático, español o inglés.
  - Iniciar con Windows: acceso en la carpeta Inicio, como Pixbeast.
  - Actualizar solo: opcional y apagado de inicio, con el mismo aviso de Pixbeast.
  - Restablecer: pide 2 clics.

## 3. Rendimiento
Hay que medir antes y después con `--prueba-cpu` y la memoria en el Administrador de tareas.
- **Sin sondeo:**
  - Hoy revisa cada 2 s si hay pantalla completa.
  - Lo cambio a dos avisos de Windows: se registra como appbar sin reservar espacio (recibe `ABN_FULLSCREENAPP`) y usa `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)`, más `SHQueryUserNotificationState`.
  - Sin eventos: 0 % de CPU.
- **Escondida, la ventana se achica a la franja:** hoy toda la ventana de 133×716 se vuelve a dibujar con cada cuadro del arcoíris. Achicada, cada cuadro cuesta unas 12 veces menos.
- **Animación:**
  - Ajuste "Animar borde": siempre, solo abierta o nunca.
  - Respeta "Efectos de animación" apagado en Windows.
  - Se detiene con pantalla completa, como hoy.
- **Íconos:** se cargan al tamaño real según los DPI y se congelan. Se sueltan al esconderse; ya existe `Adelgazar()`.
- **Pantallas:** se reacomoda cuando cambian los monitores o los DPI (`DisplaySettingsChanged` además de `WorkArea`).
- Se mantienen: render sin GPU, ventana que no roba el foco y fuera de Alt+Tab.

## 4. Pruebas sin ventanas (como Pixbeast)
Se corren en una carpeta temporal en `C:\dev` o el scratchpad, nunca en AppData por la virtualización de Claude.
- `--prueba-datos`:
  - Guardar y leer, líneas malas y archivo cortado (usa `.bak`).
  - Importar `barra.txt` viejo, agregar, reordenar y quitar.
  - Si algo falla, sale con código 1.
- `--prueba-iconos`: saca los íconos de notepad.exe, de un .lnk y de un .url a PNG.
- `--vista <carpeta>`: dibuja cada estilo × forma × lado, abierta y escondida. Sirve para revisar los estilos y para las capturas del README.
- `--prueba-cpu`: CPU escondida y abierta, comparada con la barra actual.
- Instalador: `/probar <carpeta>` y `/vista <png>`, ya existen en el de Pixbeast.

## 5. Publicar (solo cuando digas "súbela")
- Pruebas la versión local primero, corriéndola desde **tu** PowerShell. Lo de iniciar con Windows y el instalador solo se puede comprobar ahí.
- `empaquetar.ps1` arma `dist\Lateral-1.0.zip`, su `.zip.sig` y `Lateral-Setup.exe`.
- **Firma:** propongo usar tu misma llave de Pixbeast (`%USERPROFILE%\.pixbeast\firma_privada.xml`, que nunca leo). El actualizador además revisa que el zip traiga `Lateral.exe`, para que no le puedan colar un paquete de Pixbeast.
- `gh repo create amper217/Lateral --public`, las mismas reglas de protección de main, el Release con huellas SHA-256 y una guía PDF de instalación.
- Repaso de datos personales antes del primer push: sin tu nombre, correo, rutas ni tus juegos.

## Archivos clave que se reutilizan
- `C:\dev\barra-juegos\BarraJuegos.cs`: estilo GX (`Chaflan`, `Dibujar`), `Mover`, `SinFoco`, `Vista`, `ProbarCpu`, `Adelgazar`.
- `C:\dev\mascota\Instalador.cs`: instalador, desinstalación y registro en Aplicaciones.
- `C:\dev\mascota\Mascota.cs`, clase `Actualizador`: búsqueda en GitHub, verificación de firma y reemplazo del exe.
- `C:\dev\mascota\empaquetar.ps1`, `compilar.ps1` y `herramientas\firmar_release.ps1`.

## Verificación
1. Las cuatro pruebas sin ventanas pasan.
2. Las miniaturas de `--vista` se ven bien en todos los estilos y lados.
3. `--prueba-cpu`: igual o menos CPU que la barra actual, y 0 % escondida sin arcoíris.
4. Tú pruebas `Lateral_nueva.exe` desde tu PowerShell: arrastrar apps, reordenar, clic derecho, Ajustes en vivo, izquierda y derecha, otro monitor, juego en pantalla completa e importar tu `barra.txt`.
5. Después, el instalador en tu PC. Con tu "súbela", el repo y el Release.

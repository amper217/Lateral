# Lateral

**Una barra lateral de apps y juegos para Windows.** Se pega al borde de la pantalla, se esconde a una franja de 9 px y sale al pasar el mouse. Gratis, sin anuncios y sin cuentas.

[English](README.en.md)

**[⬇ Descargar Lateral-Setup.exe](https://github.com/amper217/Lateral/releases/latest/download/Lateral-Setup.exe)** · Windows 10 y 11 · ábrelo en tu computadora, no en el celular.

Si Windows dice *"Windows protegió su PC"*, da clic en **Más información** y luego en **Ejecutar de todas formas**. Sale porque Lateral es nueva y poco conocida, no porque tenga algo malo.

![Lateral en sus seis estilos](docs/capturas/rgb.png)

## Qué hace

- **Agregas apps soltándolas encima.** Un .exe, un acceso directo, un acceso de Steam o Epic, una carpeta o cualquier archivo. Se agrega justo donde lo sueltas, también sobre la franja escondida.
- **Íconos automáticos y en alta definición.** Los saca del propio programa (256 px) y los guarda en una caché, así la barra arranca al instante.
- **Se ordena arrastrando.** Clic derecho en un ícono para abrir como administrador, abrir su ubicación, cambiarle el nombre o el ícono, agregar un separador o quitarlo.
- **Accesos especiales:** Inicio de Windows, Buscar, la Papelera (se vacía con clic derecho), PowerShell normal o como administrador, Terminal, Mostrar escritorio, Configuración, Panel de control, Bloquear, Reiniciar y Apagar.
- **Carpetas y pilas:** una carpeta se abre en un panel propio, con las columnas, el orden y los archivos ocultos a tu gusto. Clic derecho en un archivo da el menú de Windows, y arrastrarlo afuera lo copia. Una pila junta varias apps en un solo ícono.
- **Apps abiertas:** un punto marca las que están abiertas, y un clic las trae al frente, las minimiza o pasa entre sus ventanas. Si quieres, las que no fijaste también salen en la barra, al final o entre tus grupos. Con clic derecho cierras sus ventanas o finalizas el proceso, como en el Administrador de tareas.
- **Atajo de teclado** para mostrarla u ocultarla (Ctrl+Alt+L de fábrica) y, si quieres, esconde la barra de tareas de Windows.
- **Ícono junto al reloj:** un clic abre Ajustes; con clic derecho muestras u ocultas las barras y Cenit, buscas actualización, reinicias o cierras Lateral (y la barra de tareas de Windows vuelve como estaba).
- **Si no caben todos los íconos**, se achican o la barra se desplaza: tú eliges.
- **Diecisiete estilos:** Gamer RGB (arcoíris que corre por el borde), Aurora, Atardecer, Océano, Gamer GX, Neón con tu color, Oscuro, Claro, Cristal, Cristal oscuro y Cristal blanco, más seis de material, sólidos y con su mueble: madera (como la cubierta de un barco, con barandales), agua, metal, tierra, lava y hielo. Tres formas: en punta, redondeada o recta.
- **Un sticker si quieres:** una criatura que se asoma por la orilla de la barra con las manos apoyadas. Ocho para elegir, en dibujo ilustrado o en pixel art.
- **Ajustes que se aplican al momento**, sin botón Aplicar: lado (derecha o izquierda), monitor, altura, tamaño de los íconos, zoom, nombres, retrasos para mostrarse y esconderse, idioma (español o inglés) e iniciar con Windows.
- **Cenit, una barra arriba (viene encendida, se apaga en Ajustes):** la app de enfrente, la música que suena, los íconos ocultos de la bandeja, red, volumen, batería, un botón para pasar de audífonos a altavoz con un clic, la fecha y la hora, y el uso de la PC (CPU, RAM, GPU, VRAM, red y disco). Cada cosa va a la izquierda, al centro o a la derecha. Su portapapeles guarda lo último que copiaste (hasta 10: texto, imágenes o archivos), con un clic vuelve a copiar algo y lo que fijes no se borra. Tiene su propio estilo, colores, transparencia, letra, alto, modo flotante, temas que guardas y copias a otra PC, y puede esconderse sola.
- **Puede apartar su espacio** como la barra de tareas, para que las ventanas no queden debajo.
- **Se quita del camino:** se oculta sola con juegos y videos en pantalla completa en su monitor (no con ventanas maximizadas), y la tecla Windows la vuelve a mostrar.
- **Las apps de la Tienda de Microsoft** también muestran su ícono y sus ventanas abiertas.
- **Ligera:** sin GPU, no roba el foco, fuera de Alt+Tab. Escondida, la barra gasta 0 % de CPU: el borde de colores solo se anima con la barra abierta, y Windows le avisa cuando algo cambia (volumen, ventanas, red) en vez de preguntarlo cada segundo.
- **Con topes:** cuando no la tocas entra en el modo eficiencia de Windows y no ocupa más de unos 120 MB de memoria física; nunca usa más de dos núcleos, y si algo se queda gastando de más (procesador o memoria), se reinicia sola. Lo que abres desde ella no hereda nada de esto. Los números se ajustan solos a la memoria y los núcleos de tu PC, y puedes cambiarlos o quitarlos en Ajustes → General → Consumo.

| Detalles | Ajustes |
|---|---|
| ![Primera vez, nombres, tamaños](docs/capturas/otras.png) | ![Ventana de Ajustes](docs/capturas/ajustes_es.png) |

![Fondos de madera, agua, metal, tierra, lava y hielo, con stickers](docs/capturas/materiales.png)

## Instalar

1. Baja **[Lateral-Setup.exe](https://github.com/amper217/Lateral/releases/latest/download/Lateral-Setup.exe)** en tu computadora. Es lo único que necesitas: los demás archivos de la [página de versiones](https://github.com/amper217/Lateral/releases/latest) (el .zip, el .sig, el PDF y el código) no hacen falta.
2. Ábrelo. Si sale *"Windows protegió su PC"*, da clic en **Más información** y luego en **Ejecutar de todas formas**.
3. Dale **Instalar**. No necesita permisos de administrador.
4. Lateral aparece en el borde derecho de tu pantalla con un recuadro que dice *Suelta aquí tus apps*: arrastra encima tus programas y juegos. Cuando ya tiene apps se esconde en la orilla; acerca el mouse y sale. La barra de arriba es Cenit, también de Lateral (se apaga en Ajustes).

¿Ya la tienes abierta y la cerraste? Ábrela desde el menú Inicio. Si está abierta, abrirla otra vez abre sus Ajustes.

Se desinstala desde *Configuración > Aplicaciones* como cualquier programa.

**¿Cómo se usa?** La [guía de uso](docs/guia/Guia-de-uso-Lateral.pdf) (PDF, en español) explica todo: agregar y acomodar tus apps, pilas y carpetas, estilos y stickers, posición, varias barras, Cenit, el ícono junto al reloj y preguntas frecuentes.

### Actualizar sola (opcional)

Viene apagada. Si la enciendes en Ajustes, una vez al día revisa este repositorio y **solo instala versiones firmadas por el autor**: el zip trae una firma RSA de 3072 bits que se revisa antes de abrirlo. Para no esperar al día siguiente, *Ajustes > General > Buscar actualización* revisa al momento, aunque esté apagada.

### Si usabas otra barra con `barra.txt`

*Ajustes > Apps > Importar barra.txt…* trae tus apps con sus íconos, el borde y si se escondía. Al revés, *Exportar barra.txt…* guarda las apps de una barra con sus íconos (en una carpeta junto al archivo), para pasarlas a otra barra o a otra PC.

## Dónde guarda tus cosas

Todo va junto a `Lateral.exe` (con el instalador, en `%LOCALAPPDATA%\Lateral`):

- `lateral.txt`: tus apps (`Nombre|icono|ruta`, `---` es un separador).
- `ajustes.txt`: tus ajustes.
- `iconos\`: la caché de íconos.
- `pilas\`: lo que pusiste en cada pila.

Se guardan sin riesgo: primero en un archivo temporal y luego se cambia por el bueno, dejando un `.bak`. Si un archivo quedó cortado (un apagón), se usa el `.bak`.

## Compilar

El código está aquí para que puedas revisarlo. Puedes compilarlo en tu computadora, pero no repartir versiones modificadas (ver la licencia).

Solo necesitas Windows: usa el compilador de C# que ya trae .NET Framework 4.x.

```powershell
.\compilar.ps1 -Prueba
```

Deja `Lateral_nueva.exe` y corre las pruebas sin ventanas. Cada una se puede correr sola:

- `--prueba-datos <carpeta>`: guardar, leer, líneas malas, archivos cortados, importar, firmas.
- `--prueba-iconos <carpeta>`: íconos de un .exe, un .lnk, un .url de Steam y de Epic, una carpeta.
- `--prueba-barra <carpeta>`: la barra fuera de la pantalla: soltar, reordenar, esconderse y la ventana de Ajustes.
- `--prueba-cpu <carpeta>`: CPU escondida y abierta en cada estilo.
- `--vista <carpeta>`: dibuja cada estilo, forma y lado en PNG.

`empaquetar.ps1` arma el zip del Release y `Lateral-Setup.exe`, y prueba el instalador con `/probar`.

## Licencia

Gratis, todos los derechos reservados. Puedes usarla donde quieras y compartir el instalador oficial; el código se publica para revisarlo, no para copiarlo. Solo el autor desarrolla Lateral, así que no se aceptan pull requests. Los errores y las ideas sí: abre un Issue. Ver [LICENSE](LICENSE).

# Sistema Botica

Aplicación de escritorio para una botica de barrio en Perú. Cubre ventas con ticket, caja, compras por lote, control de vencimientos con FEFO, inventario con kardex, reportes y respaldos.

**Autor:** David Antony Castillon Chumpitaz

---

## Tecnologías

| Capa | Herramienta |
|---|---|
| Lenguaje / plataforma | C# · .NET 10 (LTS) |
| Interfaz | WPF con MVVM (CommunityToolkit.Mvvm), tema propio y una sola ventana con menú |
| Base de datos | SQLite + Entity Framework Core 10 con migraciones |
| Reportes | ClosedXML (Excel), QuestPDF (PDF) y CSV |
| Ticket | FlowDocument de WPF para impresora térmica de 80 o 58 mm |
| Pruebas | xUnit, con SQLite en memoria y las migraciones reales |
| Instalador | Inno Setup 6 (ejecutable único, sin requerir .NET instalado) |

## Estructura

```
Botica.slnx
├── Botica.Core    → Entidades, migraciones, reglas y servicios (ventas, caja, compras, lotes, inventario, reportes, respaldos)
├── Botica.App     → WPF: ventana principal, vistas, ViewModels, ticket y estilos
├── Botica.Tests   → Pruebas de ventas FEFO, anulaciones, compras, caja, kardex y seguridad
└── instalador     → Script e instalador de Inno Setup
```

Cada operación abre su propio contexto de base de datos (`IDbContextFactory`). Así, un error o un formulario sin guardar no deja cambios pendientes que se graben después sin querer.

## Módulos

- **Ventas (F2):**
  - Busca por nombre, genérico, laboratorio o código de barras, sin importar tildes ni mayúsculas.
  - El lector de código de barras agrega el producto directo al carrito.
  - Si el carrito tiene productos con receta, avisa al cajero.
  - Cobra en efectivo (con vuelto), Yape, Plin, tarjeta o transferencia.
  - Cada venta recibe un correlativo (T001-000001) y se imprime el ticket.
- **FEFO real:**
  - La venta descuenta primero el lote que vence antes.
  - **Nunca vende unidades vencidas.**
  - Cada venta guarda de qué lote salió cada unidad. Al anular, el stock vuelve a esos mismos lotes.
- **Caja (F3):** apertura, ingresos y egresos. Calcula el efectivo esperado y, al cerrar, muestra el sobrante o el faltante.
- **Compras:** ingreso por lote y vencimiento. Rechaza lotes ya vencidos y actualiza el último costo.
- **Inventario:**
  - Kardex por producto, con el saldo inicial del stock importado.
  - Ajustes de entrada y salida. Las salidas descuentan primero lo vencido.
- **Vencimientos:** lotes próximos a vencer y vencidos. Permite dar de baja un lote vencido.
- **Reportes:**
  - Ventas por producto y por usuario, compras por proveedor, ganancia por día y stock.
  - La ganancia usa el costo del día de la venta.
  - Se exportan a Excel, CSV o PDF.
- **Productos, categorías, laboratorios y proveedores.** El stock de un producto existente solo cambia con compras, ventas y ajustes, para que el kardex cuadre.
- **Usuarios y roles:**

  | Rol | Módulos |
  |---|---|
  | Administrador | Todo |
  | Químico farmacéutico | Mostrador, almacén y reportes |
  | Cajero | Ventas y caja |
  | Almacenero | Compras, inventario y catálogo |
- **Seguridad:**
  - No hay usuarios de fábrica: el primer uso pide crear al administrador.
  - Las contraseñas deben tener mínimo 8 caracteres, con letras y números, y se guardan cifradas con PBKDF2.
  - Tras 5 intentos fallidos el usuario se bloquea 2 minutos.
  - No se puede desactivar al único administrador.
- **Respaldos:**
  - Se crea un respaldo automático cada día y se conservan los últimos 15.
  - Se pueden crear respaldos manuales y copiarlos a una USB.
  - Al restaurar, el sistema valida el archivo y guarda antes una copia de seguridad.
- **Auditoría** de cambios de precio, ajustes, bajas y anulaciones, e historial de accesos.
- **Importación desde Excel** de categorías, laboratorios, proveedores y productos.

## Instalación en la PC del cliente

1. Copia `Botica-Instalador-2.0.0.exe` a la PC.
2. Ábrelo. Como el instalador no tiene firma digital, Windows puede mostrar *"Windows protegió su PC"*: pulsa **Más información → Ejecutar de todas formas**.
3. Sigue el asistente. No pide permisos de administrador ni necesita internet.
4. **Primer uso:** escribe el nombre de la botica y crea la cuenta del administrador.
5. En **Configuración**, completa RUC, dirección, impresora y ancho del ticket (80 o 58 mm), y prueba la impresión.

Los datos quedan en `%LOCALAPPDATA%\Botica\` (`botica.db`, `Backups\`, `errores.log`). Al desinstalar **no se borran**. Al instalar una versión nueva, la base se actualiza sola y conserva todo.

## Generar el instalador

Requisitos: SDK de .NET 10 e Inno Setup 6 (`winget install JRSoftware.InnoSetup`).

```
powershell -ExecutionPolicy Bypass -File instalador\generar-instalador.ps1
```

El script ejecuta las pruebas, publica `Botica.exe` autocontenido (win-x64) en `publicar\` y compila el instalador en `instalador\Salida\`. Para una versión nueva, cambia `Version` en `Directory.Build.props` y en `instalador\Botica.iss`.

## Desarrollo

1. Abre `Botica.slnx` en Visual Studio 2026 (o 2022 17.13+) con *Desarrollo de escritorio de .NET*.
2. Define **Botica.App** como proyecto de inicio y presiona **F5**.
3. Pruebas: `dotnet test`.
4. Nueva migración: `dotnet ef migrations add Nombre -p Botica.Core -s Botica.Core -o Data/Migrations`.

Opciones de línea de comandos:

| Opción | Uso |
|---|---|
| `--carpeta-datos <ruta>` | Usa otra carpeta de datos (por ejemplo una USB) |
| `--datos-demo` | Solo en Debug: base temporal con productos, lotes y ventas de ejemplo (`admin` / `admin1234`) |
| `--datos-demo --entrar` | Solo en Debug: abre directo como administrador |
| `--datos-demo --capturas <carpeta>` | Solo en Debug: guarda un PNG de cada pantalla y del ticket |

## Atajos

| Tecla | Acción |
|---|---|
| F1 | Inicio |
| F2 | Ventas |
| F3 | Caja |
| F4 | Productos |
| Enter (buscador de ventas) | Buscar o agregar por código de barras |
| F9 | Cobrar |

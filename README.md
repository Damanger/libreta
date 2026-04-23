# Libreta

Aplicacion nativa para Windows en C# y WPF con soporte basico de stylus.

## Incluye

- Creacion de libretas nuevas
- Varias paginas por libreta
- Estilos de hoja: blanca, rayada y cuadricula
- Color de escritura
- Grosor de lapiz
- Borrador
- Guardado automatico de trazos y metadatos

## Requisitos

- Windows
- .NET 8 SDK o Visual Studio 2022 con la carga de trabajo de desarrollo de escritorio con .NET

## Ejecutar

```powershell
dotnet build
dotnet run
```

## Abrir con doble clic

Si no quieres usar `dotnet run` cada vez:

- abre `Abrir Libreta.cmd` en la raiz del proyecto, o
- abre `Ejecutable\Libreta.exe`

La carpeta `Ejecutable` contiene una copia lista para abrir de la app con sus archivos necesarios.

## Donde guarda los datos

La app guarda las libretas en:

```text
%LOCALAPPDATA%\Libreta
```

Cada libreta se guarda en su propia carpeta con:

- `metadata.json` para nombre, paginas y estilo de hoja
- archivos `.isf` para los trazos de tinta de cada pagina

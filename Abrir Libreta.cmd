@echo off
setlocal

set "APP_DIR=%~dp0Ejecutable"
set "APP_EXE=%APP_DIR%\Libreta.exe"

if not exist "%APP_EXE%" (
  echo No se encontro "%APP_EXE%".
  echo Verifica que la carpeta "Ejecutable" exista junto a este archivo.
  pause
  exit /b 1
)

start "" "%APP_EXE%"
exit /b 0

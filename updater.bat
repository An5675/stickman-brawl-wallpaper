@echo off
setlocal enabledelayedexpansion
rem Aggiornamento di StickBrawl.
rem Se il repo e' pubblico su GitHub scarica lo zip di main; altrimenti (repo privato o
rem senza rete) copia dalla share. In entrambi i casi poi compila con compila.bat.
rem Repo pubblico: github.com/An5675/stickman-brawl-wallpaper (fork del motore, branch main).
set "REPO=An5675/stickman-brawl-wallpaper"
set "SHARE=\\192.168.10.52\Wallpaper\StickBrawl"
set "HERE=%~dp0"
set "TMP=%TEMP%\stickbrawl-upd"
set "URL=https://codeload.github.com/%REPO%/zip/refs/heads/main"
set "ZIP=%TMP%\stickbrawl.zip"

if exist "%TMP%" rd /s /q "%TMP%" >nul 2>&1
mkdir "%TMP%" >nul 2>&1

echo Cerco aggiornamenti su github.com/%REPO% ...
powershell -NoProfile -ExecutionPolicy Bypass -Command "try { Invoke-WebRequest -UseBasicParsing -Uri '%URL%' -OutFile '%ZIP%' -TimeoutSec 15; exit 0 } catch { exit 1 }"
if errorlevel 1 goto share

echo Scaricato: estraggo ...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Expand-Archive -LiteralPath '%ZIP%' -DestinationPath '%TMP%\x' -Force"
set "ROOT="
for /d %%D in ("%TMP%\x\*") do set "ROOT=%%D"
if not defined ROOT goto share
if /I "%HERE%"=="%SHARE%\" goto build
robocopy "!ROOT!" "%HERE%" /MIR /XD .git /NFL /NDL /NJH /NJS >nul
goto build

:share
echo GitHub non disponibile: copio dalla share %SHARE%
if /I "%HERE%"=="%SHARE%\" goto build
if not exist "%SHARE%\src\Shell.cs" (
  echo Progetto non trovato in "%SHARE%"
  pause
  exit /b 1
)
robocopy "%SHARE%" "%HERE%" /MIR /XD .git /NFL /NDL /NJH /NJS >nul

:build
call "%HERE%compila.bat"

@echo off
setlocal
rem Compila StickBrawl.exe. Funziona anche lanciato da una share (pushd mappa la UNC).
pushd "%~dp0" || (echo Non riesco ad aprire la cartella del progetto & pause & exit /b 1)
echo Progetto: %CD%
if not exist "src\Shell.cs" goto nosrc
if not exist "lib\Microsoft.Web.WebView2.Core.dll" goto nolib
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" goto nocsc
> "src\BuildStamp.cs" echo namespace StickBrawl
>>"src\BuildStamp.cs" echo {
>>"src\BuildStamp.cs" echo     static class BuildStamp
>>"src\BuildStamp.cs" echo     {
>>"src\BuildStamp.cs" echo         public const string Value = "%DATE% %TIME%";
>>"src\BuildStamp.cs" echo     }
>>"src\BuildStamp.cs" echo }
echo Compilo con "%CSC%" ...
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /unsafe /win32icon:src\app.ico /out:StickBrawl.exe /r:lib\Microsoft.Web.WebView2.Core.dll /r:lib\Microsoft.Web.WebView2.WinForms.dll /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs
if errorlevel 1 goto fail
copy /y lib\*.dll . >nul
echo.
echo File creato:
dir /b /tw StickBrawl.exe
echo.
echo StickBrawl.exe pronto. Avvialo con un doppio clic DA QUESTA CARTELLA:
echo   %CD%\StickBrawl.exe
popd
pause
exit /b 0

:nosrc
echo ERRORE: manca src\Shell.cs in "%CD%"
popd
pause
exit /b 1

:nolib
echo ERRORE: mancano le DLL WebView2 in "%CD%\lib"
popd
pause
exit /b 1

:nocsc
echo ERRORE: csc.exe non trovato (serve .NET Framework 4.x installato)
popd
pause
exit /b 1

:fail
echo.
echo COMPILAZIONE FALLITA - leggi gli errori qui sopra
popd
pause
exit /b 1

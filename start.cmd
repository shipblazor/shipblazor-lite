@echo off
rem Double-click this file to start the app. Close this window to stop it.
cd /d "%~dp0"
title SaaSStarter

where dotnet >nul 2>nul
if errorlevel 1 goto nodotnet
dotnet --list-sdks | findstr /b "10." >nul
if errorlevel 1 goto nodotnet

echo.
echo  Starting SaaSStarter...
echo  The first start takes a minute or two. Your browser opens by itself.
echo.
echo  Create an account on the page that opens. The confirmation email
echo  appears under "Email outbox" while you develop.
echo.
echo  Close this window to stop the app.
echo.

rem Open the browser as soon as the app answers.
start "" /b powershell -NoProfile -WindowStyle Hidden -Command "for($i=0;$i -lt 300;$i++){try{Invoke-WebRequest http://localhost:5226/health -UseBasicParsing -TimeoutSec 2 | Out-Null; Start-Process 'http://localhost:5226/Account/Register'; break}catch{Start-Sleep 1}}"

dotnet run --project src\SaaSStarter.Web --launch-profile http -- --urls=http://localhost:5226
pause
goto :eof

:nodotnet
echo.
echo  The .NET 10 SDK is needed and isn't installed yet.
echo  Your browser will open the download page. Install it, then double-click start.cmd again.
echo.
start "" https://dotnet.microsoft.com/download/dotnet/10.0
pause

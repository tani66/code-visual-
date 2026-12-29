@echo off
rem One double-click starts everything: Code Visual and the demo app. The browser opens when they are ready.
title Code Visual (keep this open)

rem If it is already running, just open the browser.
netstat -ano | findstr /r /c:":5100 .*LISTENING" >nul && goto open

echo Starting Code Visual. The browser will open by itself, please wait...
cd /d "%~dp0web"
if not exist node_modules call npm install || goto fail
call npm run build || goto fail

netstat -ano | findstr /r /c:":5200 .*LISTENING" >nul || start "Demo app (keep this open)" /min /d "%~dp0samples\demo-app" cmd /k dotnet run

rem Wait until both are running, then open the pages.
start "" /b powershell -NoProfile -Command "foreach ($port in 5200, 5100) { for ($i = 0; $i -lt 90; $i++) { try { $c = New-Object Net.Sockets.TcpClient('localhost', $port); $c.Close(); break } catch { Start-Sleep 1 } }; Start-Process ('http://localhost:' + $port) }"

cd /d "%~dp0connector"
rem Not "dotnet run": that would also close every backend started with the Run button when this window closes.
dotnet build -nologo -v quiet -clp:ErrorsOnly || goto fail
set ASPNETCORE_ENVIRONMENT=Development
dotnet bin\Debug\net10.0\CodeVisual.Connector.dll
echo.
echo Code Visual has stopped. If there is an error above, read it.
pause
exit /b

:open
start "" http://localhost:5200
start "" http://localhost:5100
exit /b

:fail
echo.
echo Code Visual could not be built. Read the error above.
pause

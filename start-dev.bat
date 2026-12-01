@echo off
setlocal
cd /d "%~dp0"

echo === PokeDeckBuilder dev launcher ===

REM -- 1. Make sure Docker Desktop is running ------------------------------
docker info >nul 2>&1
if errorlevel 1 (
    echo Docker not running - starting Docker Desktop...
    start "" "C:\Program Files\Docker\Docker\Docker Desktop.exe"
    echo Waiting for Docker engine...
    :waitloop
    timeout /t 3 /nobreak >nul
    docker info >nul 2>&1
    if errorlevel 1 goto waitloop
)
echo Docker engine is up.

REM -- 2. Start the backend stack (api, worker, ml, postgres) --------------
echo Starting containers...
docker compose up -d --build
if errorlevel 1 (
    echo docker compose failed - see output above.
    pause
    exit /b 1
)

REM -- 3. Start the Vite dev server in its own window -----------------------
echo Starting web app...
start "PokeDeckBuilder Web" cmd /k "cd /d "%~dp0web" && npm run dev"

REM -- 4. Open the browser --------------------------------------------------
timeout /t 3 /nobreak >nul
start http://localhost:5173

echo.
echo All services launching:
echo   API:      http://localhost:5080
echo   Web:      http://localhost:5173
echo   Stop stack later with: docker compose down
echo.
pause
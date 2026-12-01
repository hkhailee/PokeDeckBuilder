@echo off
cd /d "%~dp0"

echo Stopping containers...
docker compose down

echo Stopping web dev server...
taskkill /fi "WINDOWTITLE eq PokeDeckBuilder Web*" /t /f >nul 2>&1

echo All PokeDeckBuilder services stopped.
pause
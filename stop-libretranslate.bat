@echo off
cd /d "%~dp0"
docker compose down
echo LibreTranslate stopped. Run start-libretranslate.bat to start it again.
pause

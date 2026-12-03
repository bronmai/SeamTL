@echo off
cd /d "%~dp0"

where docker >nul 2>nul
if errorlevel 1 (
  echo Docker is not installed.
  echo Install Docker Desktop from https://www.docker.com/products/docker-desktop/
  echo then run this file again.
  pause
  exit /b 1
)

docker info >nul 2>nul
if errorlevel 1 (
  echo Docker is installed but not running.
  echo Start Docker Desktop, wait until it says it is running, then run this file again.
  pause
  exit /b 1
)

echo Starting LibreTranslate...
echo The FIRST start downloads the language models and can take several minutes.
docker compose up -d
if errorlevel 1 (
  echo.
  echo Something went wrong starting LibreTranslate. See the message above.
  pause
  exit /b 1
)

echo.
echo LibreTranslate is starting at http://localhost:5000
echo If SeamTL cannot connect yet, wait a minute and try again (models are still loading).
echo It will start automatically with Docker Desktop from now on.
pause

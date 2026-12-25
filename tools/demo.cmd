@echo off
rem Double-click to bring the demo to life: drivers, a traffic jam and friends on the move. Close the window to stop.
title Komyut demo
where node >nul 2>nul || (echo Install Node.js 22 or newer from nodejs.org first. & pause & exit /b)
node "%~dp0demo.mjs" %*
pause

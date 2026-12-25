@echo off
rem Double-click to put the five demo drivers on the map. Close the window to stop.
title Komyut demo drivers
node "%~dp0demo-drivers.mjs" %*
pause

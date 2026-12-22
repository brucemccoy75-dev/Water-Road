@echo off
rem Opens the playtest heatmap in the browser (Tools\heatmap.ps1).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0heatmap.ps1"
if errorlevel 1 pause

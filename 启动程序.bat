@echo off
echo ====================================
echo NexusLauncher 启动器
echo ====================================
echo.
echo 正在启动自包含版本（无需安装.NET）...
echo.
start "" "publish\NexusLauncher.exe"
echo.
echo 如果程序没有启动，请手动运行:
echo publish\NexusLauncher.exe
echo.
pause

@echo off
setlocal EnableExtensions DisableDelayedExpansion

for %%D in ("%~dp0.") do set "project_dir=%%~fD"
set "godot_exe=%GODOT%"
if not defined godot_exe (
    for %%G in (Godot_v4.6.3-stable_mono_win64_console.exe godot-mono.exe godot.exe) do (
        if not defined godot_exe set "godot_exe=%%~$PATH:G"
    )
)
if not defined godot_exe (
    >&2 echo Set GODOT to the path to your Godot .NET executable.
    exit /b 1
)
for %%G in ("%godot_exe%") do if exist "%%~dpnG_console.exe" set "godot_exe=%%~dpnG_console.exe"

"%godot_exe%" --version | findstr /i /c:".mono." >nul
if errorlevel 1 (
    >&2 echo Breakwater requires the .NET build of Godot. Check the GODOT path.
    exit /b 1
)

dotnet.exe build "%project_dir%\Faultline.csproj" --configuration Release --nologo || exit /b 1

rem Godot loads assemblies from bin/Debug when launching an unpackaged project.
set "managed_bin=%project_dir%\.godot\mono\temp\bin"
xcopy "%managed_bin%\Release\*" "%managed_bin%\Debug" /s /e /h /i /y /r /q >nul || exit /b 1

"%godot_exe%" --headless --path "%project_dir%" --import || exit /b 1
"%godot_exe%" --path "%project_dir%" %*
exit /b %errorlevel%

@echo off
setlocal enabledelayedexpansion

cd /d "%~dp0"
set "OUT_EXE=%~dp0CursorFX.exe"

echo [CursorFX Windows] Checking compiler...

where dotnet >nul 2>nul
if %errorlevel%==0 (
    echo Using .NET SDK ^(dotnet publish^)...
    dotnet publish "%~dp0CursorFX.csproj" -c Release -o "%~dp0dist"
    if %errorlevel%==0 (
        copy /y "%~dp0dist\CursorFX.exe" "%OUT_EXE%" >nul
        echo Built successfully: %OUT_EXE%
        exit /b 0
    )
    echo dotnet build failed, falling back to built-in .NET Framework csc.exe...
)

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo [ERROR] No C# compiler found. Please install .NET 8 SDK or .NET Framework 4.x.
    exit /b 1
)

echo Using built-in Windows C# compiler: %CSC%
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:"%OUT_EXE%" ^
    /reference:System.dll ^
    /reference:System.Drawing.dll ^
    /reference:System.Windows.Forms.dll ^
    /resource:"%~dp0..\assets\pet\idle.png",CursorFX.Pet.idle.png ^
    /resource:"%~dp0..\assets\pet\walk1.png",CursorFX.Pet.walk1.png ^
    /resource:"%~dp0..\assets\pet\walk2.png",CursorFX.Pet.walk2.png ^
    /resource:"%~dp0..\assets\pet\run.png",CursorFX.Pet.run.png ^
    /resource:"%~dp0..\assets\pet\happy.png",CursorFX.Pet.happy.png ^
    /resource:"%~dp0..\assets\pet\eat.png",CursorFX.Pet.eat.png ^
    /resource:"%~dp0..\assets\pet\roll.png",CursorFX.Pet.roll.png ^
    /resource:"%~dp0..\assets\pet\stretch.png",CursorFX.Pet.stretch.png ^
    /resource:"%~dp0..\assets\pet\bark.png",CursorFX.Pet.bark.png ^
    /resource:"%~dp0..\assets\pet\curious.png",CursorFX.Pet.curious.png ^
    /resource:"%~dp0..\assets\pet\sleep.png",CursorFX.Pet.sleep.png ^
    /resource:"%~dp0..\assets\pet\yawn.png",CursorFX.Pet.yawn.png ^
    "%~dp0Sources\Models.cs" ^
    "%~dp0Sources\NativeMethods.cs" ^
    "%~dp0Sources\OverlayForm.cs" ^
    "%~dp0Sources\PetAgent.cs" ^
    "%~dp0Sources\PetForm.cs" ^
    "%~dp0Sources\TrayAppContext.cs" ^
    "%~dp0Sources\Program.cs"

if %errorlevel% neq 0 (
    echo [ERROR] Build failed.
    exit /b 1
)

echo Built successfully: %OUT_EXE%
echo Double-click CursorFX.exe to start!
endlocal

param([string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $PSScriptRoot 'build' }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$framework = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
& "$framework\csc.exe" /nologo /target:winexe /platform:x64 "/out:$OutputDirectory\SousaTrashBIN RDNA4 AMD.exe" /win32manifest:app.manifest /win32icon:ApplicationIcon.ico "/reference:$framework\WPF\PresentationFramework.dll" "/reference:$framework\WPF\PresentationCore.dll" "/reference:$framework\WPF\WindowsBase.dll" "/reference:$framework\System.Xaml.dll" /reference:System.Xml.Linq.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /resource:MainWindow.xaml,MainWindow.xaml /resource:settings.xml,settings.xml /resource:Hero.xaml,Hero.xaml /resource:AppIcon.png,AppIcon.png /resource:Banner.jpg,Banner.jpg /resource:BrandLogo.png,BrandLogo.png /resource:WorldBackground.png,WorldBackground.png Launcher.cs NativeFolderPicker.cs WarmProgress.cs Updater.cs XessSdk.cs LaunchFeatures.cs SaveTransfer.cs SaveAndTrainerUI.cs TrainerService.cs TrainerActions.cs FirstRun.cs UltimateOption.cs RuntimeRepair.cs WarmStatus.cs LauncherVersion.cs TrainerUninstall.cs ReferenceDesign.cs UiDesignTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Launcher build failed' }

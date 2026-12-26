$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw "找不到 .NET Framework 4.x 编译器：$csc"
}
$dist = Join-Path $root 'dist'
$build = Join-Path $root 'build'
New-Item -ItemType Directory -Force -Path $dist, $build | Out-Null

if (-not (Test-Path -LiteralPath (Join-Path $root 'assets\app.ico'))) {
    $python = Get-Command python -ErrorAction SilentlyContinue
    if ($null -eq $python) {
        throw '缺少 assets\app.ico，且未找到 python。请安装 Python 3 与 Pillow 后运行 tools\make_icon.py，或直接使用仓库中自带的图标文件。'
    }
    & $python.Source (Join-Path $root 'tools\make_icon.py')
    if ($LASTEXITCODE -ne 0) { throw '图标生成失败（需要 Pillow 与 numpy）' }
}

$files = @(
    'src\Models.cs',
    'src\RoadmapEngine.cs',
    'src\AiRouting.cs',
    'src\AiSettingsDialog.cs',
    'src\Theme.cs',
    'src\Dialogs.cs',
    'src\MainForm.cs',
    'src\EditorForm.cs',
    'src\RecordDialog.cs',
    'src\Program.cs',
    'src\AssemblyInfo.cs',
    'tests\SelfTest.cs',
    'tests\UiPreview.cs'
) | ForEach-Object { Join-Path $root $_ }

$out = Join-Path $dist '下载路线规划.exe'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 `
    "/win32icon:$(Join-Path $root 'assets\app.ico')" `
    "/win32manifest:$(Join-Path $root 'src\app.manifest')" `
    "/out:$out" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Security.dll `
    @files
if ($LASTEXITCODE -ne 0) { throw "编译失败（exit $LASTEXITCODE）" }

$report = Join-Path $build 'self-test.txt'
$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $out
$psi.Arguments = '--self-test "' + $report + '"'
$psi.UseShellExecute = $false
$psi.CreateNoWindow = $true
$psi.RedirectStandardError = $true
$psi.RedirectStandardOutput = $true
$testProcess = New-Object System.Diagnostics.Process
$testProcess.StartInfo = $psi
[void]$testProcess.Start()
if (-not $testProcess.WaitForExit(30000)) {
    try { $testProcess.Kill() } catch { }
    throw '自检超时'
}
if ($testProcess.ExitCode -ne 0) {
    if (Test-Path -LiteralPath $report) { Get-Content -Raw -Encoding utf8 -LiteralPath $report }
    throw "自检失败（exit $($testProcess.ExitCode)）"
}
Write-Output "已生成：$out"
Get-Content -Encoding utf8 -LiteralPath $report | Select-Object -Last 1

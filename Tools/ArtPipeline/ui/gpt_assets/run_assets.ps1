# 批量跑 gpt_assets/*.txt 里的提示词：每张一次 codex exec + image_gen，
# 把产物原片复制到 ArtSource/ui/<名字>_v1.png。
#
# 用法（在仓库根目录）：
#   pwsh Tools/ArtPipeline/ui/gpt_assets/run_assets.ps1
#   pwsh Tools/ArtPipeline/ui/gpt_assets/run_assets.ps1 -Only shop_bg,rest_bg
#
# 说明：
# - codex.exe 不在 PATH 里，从正在运行的 ChatGPT 进程目录反推，版本升级也不影响；
# - codex exec 成功出图后仍可能返回 exit code 1（收尾时的 socket 报错），
#   所以这里不看退出码，只看有没有拿到 png 路径；
# - 已存在的 <名字>_v1.png 不会被覆盖，改成 _v2 递增。

param([string[]]$Only = @())

$root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)))
$promptDir = $PSScriptRoot
$srcDir = Join-Path $root 'ArtSource\ui'

# codex 是 Rust 客户端，**不读 Windows 系统代理**，只看 HTTP(S)_PROXY。
# 不给就一直 "workspace routing discovery timed out"（直连被拦、TLS 超时）。
# 这里从注册表把系统代理抄过来；已有环境变量则不覆盖。
if (-not $env:HTTPS_PROXY) {
    $sysProxy = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings' `
            -ErrorAction SilentlyContinue).ProxyServer
    if ($sysProxy) {
        if ($sysProxy -notmatch '^[a-z]+://') { $sysProxy = 'http://' + $sysProxy }
        $env:HTTP_PROXY = $sysProxy
        $env:HTTPS_PROXY = $sysProxy
        Write-Host "proxy: $sysProxy (取自系统代理)"
    }
    else {
        Write-Host "proxy: 无（系统未设代理，直连可能超时）"
    }
}

$chatgpt = Get-Process ChatGPT -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $chatgpt) { Write-Error 'ChatGPT 没在运行，找不到 codex.exe'; exit 1 }
$codex = Join-Path (Split-Path $chatgpt.Path) 'resources\codex.exe'
if (-not (Test-Path $codex)) { Write-Error "codex.exe 不存在：$codex"; exit 1 }

Write-Host "codex: $codex"
New-Item -ItemType Directory -Force $srcDir | Out-Null

$files = Get-ChildItem $promptDir -Filter '*.txt' | Sort-Object Name
# powershell -File 传进来的 -Only 不会自动拆数组，'a,b,c' 是一整个字符串
$pick = @($Only | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
if ($pick.Count -gt 0) { $files = $files | Where-Object { $pick -contains $_.BaseName } }
Write-Host ("prompts: {0} -> {1} file(s)" -f $promptDir, @($files).Count)

$ok = @(); $fail = @()

foreach ($f in $files) {
    $name = $f.BaseName
    $last = Join-Path $env:TEMP "codex_last_$name.txt"
    Remove-Item $last -ErrorAction SilentlyContinue

    Write-Host "==> $name"
    $prompt = Get-Content $f.FullName -Raw
    $sw = [Diagnostics.Stopwatch]::StartNew()
    & $codex exec -C $root -s read-only --skip-git-repo-check -o $last $prompt 2>&1 | Out-Null
    $sw.Stop()

    $png = $null
    if (Test-Path $last) {
        $msg = Get-Content $last -Raw
        $m = [regex]::Match($msg, '[A-Za-z]:\\[^\r\n"`]+?\.png')
        if ($m.Success -and (Test-Path $m.Value)) { $png = $m.Value }
    }

    if (-not $png) {
        Write-Host "    FAILED ($([int]$sw.Elapsed.TotalSeconds)s)"
        $fail += $name
        continue
    }

    $dest = Join-Path $srcDir "${name}_v1.png"
    $n = 2
    while (Test-Path $dest) { $dest = Join-Path $srcDir "${name}_v$n.png"; $n++ }
    Copy-Item $png $dest -Force
    Write-Host "    OK $([int]$sw.Elapsed.TotalSeconds)s -> $dest"
    $ok += $name
}

Write-Host ''
Write-Host ("OK   {0}: {1}" -f $ok.Count, ($ok -join ', '))
if ($fail.Count -gt 0) { Write-Host ("FAIL {0}: {1}" -f $fail.Count, ($fail -join ', ')) }

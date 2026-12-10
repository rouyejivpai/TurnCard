# Regenerate the three screen backgrounds with the local codex CLI (ChatGPT image_gen).
#
# Requires: `codex login status` -> "Logged in using ChatGPT".
# If it says "Not logged in": run `codex login` and finish the OAuth flow in a browser
# (callback is localhost:1455).
#
# Usage:
#   pwsh -File Tools/ArtPipeline/ui/gpt_screen_bg.ps1             # all three
#   pwsh -File Tools/ArtPipeline/ui/gpt_screen_bg.ps1 reward      # just one
#
# Pipeline: codex exec -> newest PNG in ~/.codex/generated_images
#           -> prep_screen_bg.py (crop 16:9, 418x235, 48 colors)
#           -> overwrite Resources/Art/UI/Flow/bg_<name>.png (Unity reimports automatically)

param(
    [string[]]$Only = @()
)

$ErrorActionPreference = 'Stop'

$repo = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$codex = "C:\Users\15335\AppData\Local\OpenAI\Codex\bin\9e1da79431da526b\codex.exe"
$py = "C:\Users\15335\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe"
$prep = Join-Path $PSScriptRoot "prep_screen_bg.py"
$genRoot = Join-Path $env:USERPROFILE ".codex\generated_images"

$styleTail = " Style: pixel art, crisp hard pixel edges, no anti-aliasing, no blur, bright retro palette of about 32 colors, strong saturation, high contrast, no text, no letters, no numbers, no watermark, no UI widgets. Fill the entire 16:9 frame edge to edge."

$prompts = @{
    reward  = "Full-bleed 16:9 pixel art background of a dark theatre stage seen from the audience: heavy crimson velvet curtains framing the left and right edges, warm golden spotlights from above, empty stage center intentionally darker because UI cards will be placed on it, wooden floor planks along the bottom with a warm light pool." + $styleTail
    victory = "Full-bleed 16:9 pixel art background of a theatre stage at a triumphant finale: crimson curtains pulled open at both sides, three bright golden light beams from above, falling confetti, warm gold and crimson palette, glowing stage floor." + $styleTail
    defeat  = "Full-bleed 16:9 pixel art background of an empty theatre stage after a failed show: cold desaturated blue palette, closed dark curtains at both sides, a single dim cold spotlight, a fallen wooden crate and a leaning plank on the stage floor, scattered debris." + $styleTail
}

function Get-NewestGeneratedPng([datetime]$since) {
    Get-ChildItem $genRoot -Recurse -Filter *.png -File |
        Where-Object { $_.LastWriteTime -ge $since } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
}

function Invoke-One([string]$name) {
    Write-Host ("=== generate " + $name + " ===") -ForegroundColor Cyan
    $started = (Get-Date).AddSeconds(-5)

    $prompt = "Use the image_gen tool to generate ONE image. Do not edit files, do not run commands. " + $prompts[$name]
    & $codex exec -C $repo -s read-only --skip-git-repo-check $prompt | Out-Null

    $png = Get-NewestGeneratedPng $started
    if (-not $png) {
        Write-Warning "no new image found - codex probably failed; check 'codex login status'"
        return $false
    }

    Write-Host ("source: " + $png.FullName) -ForegroundColor DarkGray
    & $py $prep $png.FullName ("bg_" + $name)
    return $true
}

$names = if ($Only.Count -gt 0) { $Only } else { @("reward", "victory", "defeat") }

$ok = 0
foreach ($n in $names) {
    if ($prompts.ContainsKey($n) -and (Invoke-One $n)) { $ok++ }
}

Write-Host ""
Write-Host ("done " + $ok + " / " + $names.Count) -ForegroundColor Green
Write-Host "Unity reimports automatically; no code change needed."

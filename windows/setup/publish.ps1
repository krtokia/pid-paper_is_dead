#Requires -Version 7.4
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{40}$')][string]$Commit,
    [Parameter(Mandatory,ParameterSetName='Check')][switch]$Preflight,
    [Parameter(Mandatory,ParameterSetName='Publish')][string]$Directory
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
$repo='krtokia/pid-paper_is_dead'
$tag="v$Version"
$api="repos/$repo/releases"
$exe='PID-2350-Setup.exe'
if ((git branch --show-current) -cne 'main' -or @(git status --porcelain).Count -or
    (git rev-parse HEAD) -cne $Commit -or (gh api "repos/$repo/git/ref/heads/main" --jq .object.sha) -cne $Commit) {
    throw 'Push a clean, reviewed main before publishing.'
}
if (@(git ls-remote --tags "https://github.com/$repo.git" "refs/tags/$tag").Count) {
    throw "Tag $tag already exists. Choose a new version."
}
$existing=gh api ($api+'?per_page=100') | ConvertFrom-Json
foreach ($item in $existing) {
    if ($item.tag_name -ceq $tag) {throw "Release or draft $tag already exists."}
    if (!$item.draft -and !$item.prerelease -and $item.tag_name -match '^v(\d+\.\d+\.\d+)$' -and
        [version]$Matches[1] -ge [version]$Version) {throw 'Choose a newer release version.'}
}
if ($Preflight) { return }
$names=@($exe,'manifest.sig','manifest.json')
$assets=@($names | ForEach-Object {Join-Path $Directory $_})
$expected=@{}
foreach ($file in $assets) {
    $expected[[IO.Path]::GetFileName($file)]="sha256:"+((Get-FileHash $file).Hash.ToLowerInvariant())
}
& ./build/setup-github/ReleaseTest.exe $Directory
$doc=Get-Content -Raw -LiteralPath "$Directory/manifest.json" | ConvertFrom-Json
if ($doc.version -cne $Version -or "sha256:$($doc.sha256)" -ne $expected[$exe]) {throw 'Manifest mismatch'}
$expires=[DateTimeOffset]::FromUnixTimeSeconds($doc.expires)
$notes=@(
    "Windows 11 x64 공개 시험판 · Paper Is Dead"
    ""
    "설치 파일은 **$exe** 입니다. 자체 서명은 USB 런처가 검증합니다. Windows 게시자 인증은 없습니다."
    "설치 중 [qpdf 12.4.4](https://github.com/qpdf/qpdf/releases/tag/v12.4.4)를 다운로드하고 SHA-256을 확인합니다. 설치 후 인쇄에는 인터넷이 필요 없습니다."
    ""
    "보드와 드라이버 설정은 [사용법](https://github.com/$repo/blob/$tag/README.md)을 참고하세요. 다른 PC의 프린터 등록과 설치·제거는 검증 중입니다."
    ""
    "- [프로젝트 소스와 빌드 스크립트](https://github.com/$repo/tree/$tag) (AGPL-3.0-only)"
    "- [Ghostscript 10.08.1 전체 소스](https://github.com/ArtifexSoftware/ghostpdl-downloads/releases/download/gs10081/ghostscript-10.08.1.tar.xz)"
    "- [serialport 4.10.1 소스](https://static.crates.io/crates/serialport/serialport-4.10.1.crate) (MPL-2.0)"
    "- [의존성 및 고지](https://github.com/$repo/blob/$tag/docs/third-party.md)"
    "- 배포 서명 만료 $($expires.ToString('u'))"
    "- 설치 파일 SHA-256 $($doc.sha256)"
) -join [Environment]::NewLine
$payload=@{
    tag_name=$tag
    name="PID-2350 $tag"
    target_commitish=$Commit
    draft=$true
    prerelease=$false
    body=$notes
} | ConvertTo-Json
$id=$payload | gh api $api --method POST --input - --jq .id
if ($id -notmatch '^\d+$') { throw 'Could not determine draft ID' }
Write-Host "Checking draft $id for $tag"
gh release upload $tag @assets --repo $repo
$draft=gh api "$api/$id" | ConvertFrom-Json
if (!$draft.draft -or $draft.tag_name -cne $tag -or $draft.target_commitish -cne $Commit -or
    $draft.assets.Count -ne $names.Count) {throw 'Draft changed. Publication stopped.'}
foreach ($name in $names) {
    $asset=@($draft.assets | Where-Object name -CEQ $name)
    if ($asset.Count -ne 1 -or $asset[0].state -ne 'uploaded' -or $asset[0].digest -cne $expected[$name]) {
        throw "Unexpected remote asset $name. Draft retained."
    }
}
gh api "$api/$id" --method PATCH -F draft=false -f make_latest=true --jq .html_url
foreach ($attempt in 1..4) {
    $check=Start-Process ./build/setup-github/drive/Windows.exe -ArgumentList '--verify-online' -WindowStyle Hidden -Wait -PassThru
    if ($check.ExitCode -eq 0 -and (gh api "$api/latest" --jq .tag_name) -ceq $tag) {
        Write-Host "Live GitHub release verified: $tag"
        return
    }
    Start-Sleep -Seconds 5
}
throw "Release published. Check latest tag or launcher exit $($check.ExitCode)."

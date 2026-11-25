<#
  libQBAvalonia のnupkg・snupkgの簡易検査スクリプト。

  - Mode Local: ローカルで生成した検証専用の成果物を検査する。合格しても正式公開候補とは判定しない。
  - Mode CI   : GitHubホストランナー上で生成した公開候補を検査する（GITHUB_ACTIONS=true が必須）。
                絶対パスは、ランナーの作業ディレクトリ以下または正規化済み（/_/）のものだけを許容する。

  検出した機密情報そのものは出力しない（種別と件数だけを出力する）。
  追加のライブラリは使わず、PowerShell 7 と .NET の標準機能だけを使う。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $PackageDirectory,
    [ValidateSet('Local', 'CI')] [string] $Mode = 'Local',
    [string] $RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..' '..')).Path,
    [string] $ExpectedCommit,
    [string] $ReleaseTag,
    [string] $ReportPath,
    [string] $ChecksumPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression.FileSystem
try { [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false) } catch { }

$script:Report = [System.Collections.Generic.List[string]]::new()
$script:Failures = 0

function Add-Line([string] $Text) { $script:Report.Add($Text); Write-Host $Text }

function Test-Check([string] $Name, [bool] $Passed, [string] $Detail = '') {
    if ($Passed) {
        Add-Line "[PASS] $Name"
    }
    else {
        $script:Failures++
        $suffix = if ($Detail) { " ($Detail)" } else { '' }
        Add-Line "[FAIL] $Name$suffix"
    }
}

function Get-Sha256([byte[]] $Bytes) {
    [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($Bytes)).ToLowerInvariant()
}

function Read-ZipEntries([string] $Path) {
    $entries = [ordered]@{}
    $zip = [System.IO.Compression.ZipFile]::OpenRead($Path)
    try {
        foreach ($entry in $zip.Entries) {
            $stream = $entry.Open()
            try {
                $memory = [System.IO.MemoryStream]::new()
                $stream.CopyTo($memory)
                $entries[$entry.FullName] = $memory.ToArray()
            }
            finally { $stream.Dispose() }
        }
    }
    finally { $zip.Dispose() }
    return $entries
}

# ---------------------------------------------------------------- 前提
if ($Mode -eq 'CI') {
    if ($env:GITHUB_ACTIONS -ne 'true') { throw 'Mode CI は GitHub Actions 上でのみ実行できます。ローカルの成果物は Mode Local で検査してください。' }
    if (-not $env:GITHUB_WORKSPACE -or -not $env:GITHUB_RUN_ID -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Mode CI は、GitHubホストランナー上の実行（GITHUB_WORKSPACE、GITHUB_RUN_ID、RUNNER_ENVIRONMENT=github-hosted）でのみ実行できます。' }
}

if (-not $ExpectedCommit) {
    $ExpectedCommit = if ($Mode -eq 'CI') { $env:GITHUB_SHA } else { (& git -C $RepositoryRoot rev-parse HEAD).Trim() }
}
if ($ExpectedCommit -notmatch '^[0-9a-f]{40}$') { throw 'ExpectedCommit は40桁の小文字16進数で指定してください。' }

# 各値はcsprojから取得し、成果物との整合を検査する
[xml] $csproj = Get-Content -LiteralPath (Join-Path $RepositoryRoot 'libQBAvalonia.csproj') -Raw
$props = @{}
foreach ($group in $csproj.Project.PropertyGroup) {
    foreach ($node in $group.ChildNodes) {
        if ($node.NodeType -eq 'Element' -and -not $node.HasAttribute('Condition')) { $props[$node.Name] = $node.InnerText }
    }
}
$version = $props['Version']
$nupkgPath = Join-Path $PackageDirectory "$($props['PackageId']).$version.nupkg"
$snupkgPath = Join-Path $PackageDirectory "$($props['PackageId']).$version.snupkg"

Add-Line "== libQBAvalonia パッケージ検査 (Mode: $Mode)"
Add-Line "ExpectedCommit: $ExpectedCommit"

$nupkg = Read-ZipEntries $nupkgPath
$snupkg = Read-ZipEntries $snupkgPath

# ---------------------------------------------------------------- ファイル構成
$opc = @('_rels/.rels', '[Content_Types].xml')
$psmdcp = '^package/services/metadata/core-properties/[A-Za-z0-9]+\.psmdcp$'
$expectedNupkg = @("$($props['PackageId']).nuspec", 'README.md', 'LICENSE.txt', "lib/net10.0/$($props['PackageId']).dll") + $opc
$expectedSnupkg = @("$($props['PackageId']).nuspec", "lib/net10.0/$($props['PackageId']).pdb") + $opc

function Test-FileSet($Entries, [string[]] $Expected) {
    $names = @($Entries.Keys | Where-Object { $_ -notmatch $psmdcp })
    $extra = @($names | Where-Object { $_ -notin $Expected })
    $missing = @($Expected | Where-Object { $_ -notin $names })
    $hasPsmdcp = @($Entries.Keys | Where-Object { $_ -match $psmdcp }).Count -eq 1
    return [pscustomobject]@{ Ok = ($extra.Count -eq 0 -and $missing.Count -eq 0 -and $hasPsmdcp); Extra = $extra.Count; Missing = $missing.Count }
}
$r = Test-FileSet $nupkg $expectedNupkg
Test-Check 'nupkgのファイル構成が許可リストと一致' $r.Ok "余分 $($r.Extra) 件、不足 $($r.Missing) 件"
$r = Test-FileSet $snupkg $expectedSnupkg
Test-Check 'snupkgのファイル構成が許可リストと一致' $r.Ok "余分 $($r.Extra) 件、不足 $($r.Missing) 件"

# ---------------------------------------------------------------- nuspec
$dllName = "lib/net10.0/$($props['PackageId']).dll"
$pdbName = "lib/net10.0/$($props['PackageId']).pdb"

function Read-Nuspec($Entries) {
    $text = [System.Text.Encoding]::UTF8.GetString($Entries["$($props['PackageId']).nuspec"]).TrimStart([char]0xFEFF)
    return [xml] $text
}
$ns = Read-Nuspec $nupkg
$meta = $ns.package.metadata
Test-Check 'nuspec: id・version' (($meta.id -ceq $props['PackageId']) -and ($meta.version -ceq $version)) "id=$($meta.id)"
Test-Check 'nuspec: authors・copyright・description' (($meta.authors -ceq $props['Authors']) -and ($meta.copyright -ceq $props['Copyright']) -and ($meta.description -ceq $props['Description']))
Test-Check 'nuspec: ライセンス式' (($meta.license.type -ceq 'expression') -and ($meta.license.InnerText -ceq $props['PackageLicenseExpression']))
Test-Check 'nuspec: readme・projectUrl' (($meta.readme -ceq $props['PackageReadmeFile']) -and ($meta.projectUrl -ceq $props['PackageProjectUrl']))
Test-Check 'nuspec: tags' ($meta.tags -ceq ($props['PackageTags'] -replace ';', ' '))
Test-Check 'nuspec: repository の type・url' (($meta.repository.type -ceq $props['RepositoryType']) -and ($meta.repository.url -ceq $props['RepositoryUrl']))
Test-Check 'nuspec: repository commit が ExpectedCommit と一致' ($meta.repository.commit -ceq $ExpectedCommit)

$group = @($meta.dependencies.group)
Test-Check 'nuspec: 依存グループが net10.0 の1件' (($group.Count -eq 1) -and ($group[0].targetFramework -ceq 'net10.0'))
$deps = @{}
foreach ($d in @($group[0].dependency)) { if ($d) { $deps[$d.id] = $d.version } }
$expectedDeps = @{}
foreach ($pkgRef in $csproj.SelectNodes('//PackageReference')) { $expectedDeps[$pkgRef.GetAttribute('Include')] = $pkgRef.GetAttribute('Version') }
$depsEqual = ($deps.Count -eq $expectedDeps.Count -and $deps.Count -eq 5)
foreach ($k in $expectedDeps.Keys) { if (-not $deps.ContainsKey($k) -or $deps[$k] -cne $expectedDeps[$k]) { $depsEqual = $false } }
Test-Check '直接依存が5件で、csprojのPackageReferenceとバージョンまで一致' $depsEqual "件数 $($deps.Count)"
$forbiddenDep = '(?i)DataGrid|xunit|Microsoft\.NET\.Test|Microsoft\.Testing|TestPlatform|Avalonia\.Headless|Avalonia\.Themes'
Test-Check '依存に DataGrid・テスト関連パッケージがない' (@($deps.Keys | Where-Object { $_ -match $forbiddenDep }).Count -eq 0)

$sn = Read-Nuspec $snupkg
Test-Check 'snupkgのnuspec: SymbolsPackage型・repository commit' (($sn.package.metadata.packageTypes.packageType.name -ceq 'SymbolsPackage') -and ($sn.package.metadata.repository.commit -ceq $ExpectedCommit))

# ---------------------------------------------------------------- README・LICENSE
foreach ($f in 'README.md', 'LICENSE.txt') {
    $repoBytes = [System.IO.File]::ReadAllBytes((Join-Path $RepositoryRoot $f))
    Test-Check "$f がリポジトリのファイルとバイト単位で一致" ((Get-Sha256 $nupkg[$f]) -ceq (Get-Sha256 $repoBytes))
}

# ---------------------------------------------------------------- DLL・PDB
$dll = $nupkg[$dllName]
$pdb = $snupkg[$pdbName]

$peStream = [System.IO.MemoryStream]::new($dll)
$pe = [System.Reflection.PortableExecutable.PEReader]::new($peStream)
$mr = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)

$codeViewPath = $null; $codeViewGuid = $null; $codeViewStamp = $null
foreach ($entry in $pe.ReadDebugDirectory()) {
    if ($entry.Type -eq [System.Reflection.PortableExecutable.DebugDirectoryEntryType]::CodeView) {
        $cv = $pe.ReadCodeViewDebugDirectoryData($entry)
        $codeViewPath = $cv.Path; $codeViewGuid = $cv.Guid; $codeViewStamp = $entry.Stamp
    }
}

$pdbProvider = [System.Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream([System.IO.MemoryStream]::new($pdb))
$pr = $pdbProvider.GetMetadataReader()
$pdbId = $pr.DebugMetadataHeader.Id
$idBytes = [byte[]]::new(20)
for ($i = 0; $i -lt 20; $i++) { $idBytes[$i] = $pdbId[$i] }
$pdbGuid = [Guid]::new([byte[]] $idBytes[0..15])
$pdbStamp = [BitConverter]::ToUInt32($idBytes, 16)
Test-Check 'DLLのCodeView（GUID・stamp）とPDBのIDが一致' (($codeViewGuid -eq $pdbGuid) -and ($codeViewStamp -eq $pdbStamp))

# 情報バージョン（DLL）
$latin = [System.Text.Encoding]::Latin1.GetString($dll)
$infoVersion = [regex]::Matches($latin, '\d+\.\d+\.\d+\+[0-9a-f]{40}') | ForEach-Object { $_.Value } | Select-Object -Unique
Test-Check 'DLLの情報バージョンが ExpectedCommit と一致' ((@($infoVersion).Count -eq 1) -and (@($infoVersion)[0] -ceq "$version+$ExpectedCommit"))

# SourceLink
$sourceLinkGuid = [Guid]::Parse('CC110556-A091-4D38-9FEC-25AB9A351A6A')
$sourceLinkJson = $null
foreach ($h in $pr.CustomDebugInformation) {
    $c = $pr.GetCustomDebugInformation($h)
    if ($pr.GetGuid($c.Kind) -eq $sourceLinkGuid) { $sourceLinkJson = [System.Text.Encoding]::UTF8.GetString($pr.GetBlobBytes($c.Value)) }
}
$repoPath = ([Uri] $props['RepositoryUrl']).AbsolutePath.Trim('/')
$mappings = @{}
if ($sourceLinkJson) {
    $doc = ConvertFrom-Json $sourceLinkJson
    foreach ($p in $doc.documents.PSObject.Properties) { $mappings[$p.Name] = [string] $p.Value }
}
$expectedUrl = "https://raw.githubusercontent.com/$repoPath/$ExpectedCommit/*"
Test-Check 'SourceLink: 全マッピングが ExpectedCommit のリポジトリURLを指す' (($mappings.Count -ge 1) -and (@($mappings.Values | Where-Object { $_ -cne $expectedUrl }).Count -eq 0)) "マッピング $($mappings.Count) 件"

# ---------------------------------------------------------------- 型・参照・リソース・PDB文書（混入と公開API）
function Get-TypeKind($Reader, $Def) {
    $attrs = $Def.Attributes
    if ($attrs -band [System.Reflection.TypeAttributes]::Interface) { return 'interface' }
    $baseName = ''
    if (-not $Def.BaseType.IsNil) {
        if ($Def.BaseType.Kind -eq [System.Reflection.Metadata.HandleKind]::TypeReference) {
            $baseName = $Reader.GetString($Reader.GetTypeReference([System.Reflection.Metadata.TypeReferenceHandle] $Def.BaseType).Name)
        }
        elseif ($Def.BaseType.Kind -eq [System.Reflection.Metadata.HandleKind]::TypeDefinition) {
            $baseName = $Reader.GetString($Reader.GetTypeDefinition([System.Reflection.Metadata.TypeDefinitionHandle] $Def.BaseType).Name)
        }
    }
    if ($baseName -eq 'Enum') { return 'enum' }
    if ($baseName -eq 'ValueType') { return 'struct' }
    if ($baseName -in 'MulticastDelegate', 'Delegate') { return 'delegate' }
    $isAbstract = [bool]($attrs -band [System.Reflection.TypeAttributes]::Abstract)
    $isSealed = [bool]($attrs -band [System.Reflection.TypeAttributes]::Sealed)
    if ($isAbstract -and $isSealed) { return 'static class' }
    if ($isSealed) { return 'sealed class' }
    if ($isAbstract) { return 'abstract class' }
    return 'class'
}

$publicTypes = [ordered]@{}
$allTypeNames = [System.Collections.Generic.List[string]]::new()
foreach ($h in $mr.TypeDefinitions) {
    $def = $mr.GetTypeDefinition($h)
    $name = $mr.GetString($def.Name)
    if ($name -eq '<Module>' -or $name.StartsWith('<')) { continue }
    if (-not $def.GetDeclaringType().IsNil) { continue }
    $full = if ($def.Namespace.IsNil) { $name } else { "$($mr.GetString($def.Namespace)).$name" }
    $allTypeNames.Add($full)
    $vis = $def.Attributes -band [System.Reflection.TypeAttributes]::VisibilityMask
    if ($vis -eq [System.Reflection.TypeAttributes]::Public) { $publicTypes[$full] = Get-TypeKind $mr $def }
}

# テスト専用の型・参照・リソース・PDB文書の混入
# CommunityToolkit.Mvvm のソース生成器が出力するinternalの補助型（__Internals）は、製品の型として許容する
$badNamespace = @($allTypeNames | Where-Object { $_ -notmatch '^(libQBAvalonia|CompiledAvaloniaXaml)\.' -and $_ -notmatch '^CommunityToolkit\.Mvvm\.ComponentModel\.__Internals\.' })
$testLike = @($allTypeNames | Where-Object { $_ -match '(?i)\.Tests?(\.|$)|TestApp|TestResources|TestSettings|HeadlessTestSession' })
Test-Check '型が製品の名前空間（libQBAvalonia.*、生成物）だけで、テスト用の型がない' (($badNamespace.Count -eq 0) -and ($testLike.Count -eq 0)) "対象外の名前空間 $($badNamespace.Count) 件（$((@($badNamespace) | Select-Object -First 3) -join ', ')）、テスト用 $($testLike.Count) 件"

$forbiddenRef = '(?i)xunit|Microsoft\.NET\.Test|Microsoft\.TestPlatform|Microsoft\.Testing|Avalonia\.Headless|Avalonia\.Themes|DataGrid|libQBAvalonia\.Tests'
$refNames = @($mr.AssemblyReferences | ForEach-Object { $mr.GetString($mr.GetAssemblyReference($_).Name) })
Test-Check 'アセンブリ参照にテスト関連・DataGridがない' (@($refNames | Where-Object { $_ -match $forbiddenRef }).Count -eq 0) "参照 $($refNames.Count) 件"

$resNames = @($mr.ManifestResources | ForEach-Object { $mr.GetString($mr.GetManifestResource($_).Name) })
Test-Check '埋め込みリソースが !AvaloniaResources だけ' (($resNames.Count -eq 1) -and ($resNames[0] -ceq '!AvaloniaResources')) "リソース $($resNames.Count) 件"

$pdbDocs = @($pr.Documents | ForEach-Object { $pr.GetString($pr.GetDocument($_).Name) })
$testDocs = @($pdbDocs | Where-Object { $_ -match '(?i)[\\/]tests?[\\/]|xunit|Headless|\.Tests' })
Test-Check 'PDBの文書にテスト関連のソースがない' ($testDocs.Count -eq 0) "文書 $($pdbDocs.Count) 件、テスト関連 $($testDocs.Count) 件"

# 公開型の簡易ベースライン比較（型名・種別・sealed）と、NOT-PUBLIC型の確認
$baselinePublic = @{}; $notPublic = @()
foreach ($line in Get-Content -LiteralPath (Join-Path $PSScriptRoot 'public-api-baseline.txt')) {
    if ($line -match '^NOT-PUBLIC (\S+)$') { $notPublic += $Matches[1] }
    elseif ($line -match '^public (sealed class|static class|abstract class|class|interface|enum|delegate|struct) (\S+)$') { $baselinePublic[$Matches[2]] = $Matches[1] }
}
$diff = [System.Collections.Generic.List[string]]::new()
foreach ($k in $baselinePublic.Keys) { if (-not $publicTypes.Contains($k)) { $diff.Add('不足') } elseif ($publicTypes[$k] -cne $baselinePublic[$k]) { $diff.Add('種別') } }
foreach ($k in $publicTypes.Keys) { if (-not $baselinePublic.ContainsKey($k)) { $diff.Add('追加') } }
Test-Check '公開型の一覧・種別（sealedを含む）がベースラインと一致' ($diff.Count -eq 0 -and $baselinePublic.Count -gt 0) "公開型 $($publicTypes.Count) 件（ベースライン $($baselinePublic.Count) 件）、差異 $($diff.Count) 件"
Test-Check '公開すべきでない型（internal化した型）が公開されていない' (@($notPublic | Where-Object { $publicTypes.Contains($_) }).Count -eq 0 -and $notPublic.Count -gt 0) "対象 $($notPublic.Count) 件"

# ---------------------------------------------------------------- 情報保護
$allBytes = [ordered]@{}
foreach ($k in $nupkg.Keys) { $allBytes["nupkg:$k"] = $nupkg[$k] }
foreach ($k in $snupkg.Keys) { $allBytes["snupkg:$k"] = $snupkg[$k] }

function Get-Views([byte[]] $Bytes) {
    @([System.Text.Encoding]::Latin1.GetString($Bytes), [System.Text.Encoding]::Unicode.GetString($Bytes))
}

$patterns = [ordered]@{
    'メールアドレス形式'                = '[A-Za-z0-9._%+\-]{2,}@[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)+'
    '認証情報（トークン形式・鍵）'      = '(?:gh[pousr]_|github_pat_)[A-Za-z0-9_]{10,}|AKIA[0-9A-Z]{16}|-----BEGIN [A-Z ]*PRIVATE KEY-----|(?i:bearer\s+[a-z0-9\-_.=]{20,})'
    '認証関連の語'                     = '(?i)password|passwd|api[_\-]?key|secret[_\-]?key'
    'ユーザーフォルダのパス'           = '(?i)[A-Za-z]:[\\/]+Users[\\/]+|/Users/[^/\s"]+|/home/(?!runner/)[^/\s"]+'
}
foreach ($label in $patterns.Keys) {
    $count = 0
    foreach ($name in $allBytes.Keys) { foreach ($view in Get-Views $allBytes[$name]) { $count += [regex]::Matches($view, $patterns[$label]).Count } }
    Test-Check "情報保護: $label が検出されない" ($count -eq 0) "検出 $count 件（値は出力しない）"
}

# 40桁の16進文字列は、ExpectedCommit、またはビルドツールの識別子（バージョン文字列の末尾）だけを許容する
$unexpectedSha = 0
foreach ($name in $allBytes.Keys) {
    foreach ($view in Get-Views $allBytes[$name]) {
        foreach ($m in [regex]::Matches($view, '(?<![0-9a-f])[0-9a-f]{40}(?![0-9a-f])')) {
            if ($m.Value -ceq $ExpectedCommit) { continue }
            $before = $view.Substring([Math]::Max(0, $m.Index - 40), [Math]::Min(40, $m.Index))
            if ($before -match '\d+\.\d+\.\d+-[0-9A-Za-z.]+\+$') { continue }
            $unexpectedSha++
        }
    }
}
Test-Check '情報保護: ExpectedCommit以外のコミットSHA（旧SHA等）が含まれない' ($unexpectedSha -eq 0) "検出 $unexpectedSha 件（値は出力しない）"

# ---------------------------------------------------------------- 絶対パス（DLLのCodeView、PDB文書、SourceLinkのキー）
function Test-AllowedPath([string] $Path) {
    if ($Path.StartsWith('/_/')) { return $true }
    if ($Mode -eq 'CI') {
        $root = $env:GITHUB_WORKSPACE.TrimEnd('/', '\')
        return ($Path.StartsWith($root + '/') -or $Path.StartsWith($root + '\') -or $Path -ceq $root)
    }
    return $false
}
$pathItems = [System.Collections.Generic.List[string]]::new()
if ($codeViewPath) { $pathItems.Add($codeViewPath) }
foreach ($d in $pdbDocs) { $pathItems.Add($d) }
foreach ($k in $mappings.Keys) { $pathItems.Add($k) }
$normalized = @($pathItems | Where-Object { $_.StartsWith('/_/') }).Count
$absolute = @($pathItems | Where-Object { -not $_.StartsWith('/_/') -and ($_ -match '^[A-Za-z]:[\\/]' -or $_.StartsWith('/')) })
$disallowed = @($absolute | Where-Object { -not (Test-AllowedPath $_) })
Add-Line "パスの内訳: 正規化済み（/_/）$normalized 件、絶対パス $($absolute.Count) 件（CodeView 1件、PDB文書、SourceLinkのキーの合計 $($pathItems.Count) 件中）"
if ($Mode -eq 'CI') {
    Test-Check 'パス: すべてが正規化済み、またはランナーの作業ディレクトリ以下' ($disallowed.Count -eq 0) "許容外 $($disallowed.Count) 件"
}
else {
    Add-Line "[INFO] パス: ローカルのビルド環境の絶対パスが $($disallowed.Count) 件残っています（Mode Local では許容。ユーザー名・ユーザーフォルダのパスは上の情報保護検査で別に検出します）"
}

# ---------------------------------------------------------------- タグとコミットの整合
if ($ReleaseTag) {
    $tagCommit = (& git -C $RepositoryRoot rev-parse "refs/tags/$ReleaseTag^{commit}" 2>$null)
    Test-Check "リリースタグ $ReleaseTag が指すコミットが ExpectedCommit と一致" (($LASTEXITCODE -eq 0) -and ($tagCommit.Trim() -ceq $ExpectedCommit))
}
else {
    Add-Line '[INFO] release_tag の指定なし：タグとコミットの整合は確認していません（正式公開の前に、タグ指定で再実行してください）'
}

# ---------------------------------------------------------------- SHA-256の記録
$sums = [System.Collections.Generic.List[string]]::new()
foreach ($p in $nupkgPath, $snupkgPath) { $sums.Add("$(Get-Sha256 ([System.IO.File]::ReadAllBytes($p)))  $(Split-Path $p -Leaf)") }
$sums.Add("$(Get-Sha256 $dll)  $dllName (nupkg内)")
$sums.Add("$(Get-Sha256 $pdb)  $pdbName (snupkg内)")
Add-Line '== SHA-256'
foreach ($s in $sums) { Add-Line $s }
if ($ChecksumPath) { [System.IO.File]::WriteAllLines($ChecksumPath, $sums) }

# ---------------------------------------------------------------- 判定
Add-Line '== 判定'
if ($script:Failures -gt 0) {
    Add-Line "不合格: $script:Failures 件の検査が失敗しました。"
}
elseif ($Mode -eq 'Local') {
    Add-Line '合格（検証専用）: ローカルで生成した成果物は、正式公開候補ではありません。公開候補はGitHub Actionsの package-candidate ワークフローで生成します。'
}
else {
    Add-Line '合格（公開候補）: 自動検査に合格しました。採用の前に、同一コミットの通常CIがWindows・Linuxで成功していること、および初回はパスの内容を目視で確認してください。'
}

if ($ReportPath) { [System.IO.File]::WriteAllLines($ReportPath, $script:Report) }
$pe.Dispose(); $pdbProvider.Dispose()
if ($script:Failures -gt 0) { exit 1 }

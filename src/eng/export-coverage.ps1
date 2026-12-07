param(
    [Parameter(Mandatory)]
    [string]$CoverageFile,
    [Parameter(Mandatory)]
    [string]$CollectorDirectory,
    [Parameter(Mandatory)]
    [string]$OutputFile
)

$ErrorActionPreference = 'Stop'

# Avalonia emits legal CLI names containing U+0001. XML 1.0 cannot represent
# these, even as character references. Keep the original binary and encode only
# metadata display labels. All measurements and generated functions are retained.
$assemblyPath = Join-Path $CollectorDirectory 'Microsoft.CodeCoverage.Core.dll'
[void][System.Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $assemblyPath).Path)
$configuration = [Microsoft.CodeCoverage.Core.CoverageFileConfiguration]::new()
$configuration.ReadModules = $true
$configuration.ReadSkippedModules = $true
$configuration.ReadSkippedFunctions = $true
$configuration.ReadSnapshotsData = $true
$utility = [Microsoft.CodeCoverage.Core.CoverageFileUtilityV2]::new($configuration)
$cancellation = [System.Threading.CancellationToken]::None
$report = $utility.ReadCoverageFileAsync((Resolve-Path -LiteralPath $CoverageFile).Path, $cancellation).GetAwaiter().GetResult()
if ($report.Modules.Count -eq 0) {
    throw "No coverage modules were read from '$CoverageFile'."
}

function ConvertTo-XmlSafeLabel([string]$Value) {
    $invalidXmlCharacter = $false
    try {
        [void][System.Xml.XmlConvert]::VerifyXmlChars($Value)
    }
    catch [System.Xml.XmlException] {
        $invalidXmlCharacter = $true
    }

    # Escape existing _xHHHH_ sequences as well so DecodeName reverses this
    # mapping without collisions. Ordinary metadata names remain unchanged.
    if ($invalidXmlCharacter -or $Value -match '_x[0-9a-fA-F]{4,8}_') {
        return [System.Xml.XmlConvert]::EncodeLocalName($Value)
    }

    return $Value
}

foreach ($module in $report.Modules) {
    foreach ($function in $module.Functions) {
        $function.Name = ConvertTo-XmlSafeLabel $function.Name
        $function.NamespaceName = ConvertTo-XmlSafeLabel $function.NamespaceName
        $function.TypeName = ConvertTo-XmlSafeLabel $function.TypeName
    }

    foreach ($function in $module.SkippedFunctions) {
        $function.Name = ConvertTo-XmlSafeLabel $function.Name
        $function.TypeName = ConvertTo-XmlSafeLabel $function.TypeName
    }
}

# Use only the collector's public APIs and its own conversion calculations.
# An XML intermediate lets the public Cobertura exporter consume the safe labels.
$data = [Microsoft.CodeCoverage.Core.Reports.Coverage.XmlFileData]::new()
$data.Modules = $report.Modules
$data.SkippedModules = $report.SkippedModules
$resolvedOutputFile = [System.IO.Path]::GetFullPath($OutputFile)
$intermediateFile = [System.IO.Path]::ChangeExtension($resolvedOutputFile, 'coverage.xml')
$utility.WriteXmlCoverageFile($intermediateFile, $data)
[void]$utility.MergeCoverageFilesAsync($resolvedOutputFile, [string[]]@($intermediateFile),
    [Microsoft.CodeCoverage.Core.CoverageMergeOperation]::MergeToCobertura, $cancellation).GetAwaiter().GetResult()
Write-Host "Exported complete Cobertura report with XML-safe metadata labels. Original: $CoverageFile"

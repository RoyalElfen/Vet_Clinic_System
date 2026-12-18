# Source checks only. Does not launch the application, read settings or open a database.
$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$webRoot = Join-Path $projectRoot 'wwwroot'
$assetCount = 0
$routeCount = 0
$dynamicCount = 0

foreach ($view in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Views') -Filter '*.cshtml' -Recurse) {
    $source = [IO.File]::ReadAllText($view.FullName)
    foreach ($asset in [regex]::Matches($source, '(?:src|href)="~/(?<path>[^"@?]+)(?:\?[^"@]*)?"')) {
        $path = [IO.Path]::GetFullPath((Join-Path $webRoot $asset.Groups['path'].Value))
        if (-not $path.StartsWith($webRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
            -not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "Missing or invalid local asset in $($view.Name): $($asset.Groups['path'].Value)"
        }
        $assetCount++
    }

    foreach ($tag in [regex]::Matches($source, '<(?:a|form)\b[^>]*\basp-action="(?<action>[^"]+)"[^>]*>')) {
        $action = $tag.Groups['action'].Value
        $controllerAttribute = [regex]::Match($tag.Value, 'asp-controller="(?<controller>[^"]+)"')
        $controller = if ($controllerAttribute.Success) { $controllerAttribute.Groups['controller'].Value } else { $view.Directory.Name }
        if ($action.Contains('@') -or $controller.Contains('@') -or $controller -eq 'Shared') {
            $dynamicCount++
            continue
        }
        # Controller sınıfları Türkçedir; adres adı [AdresAdi("...")], eylem adı [ActionName("...")] ile korunur.
        $controllerFile = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Controllers') -Filter '*.cs' |
            Where-Object { [IO.File]::ReadAllText($_.FullName) -match ('AdresAdi\("' + [regex]::Escape($controller) + '"\)') } | Select-Object -First 1
        if (-not $controllerFile) { throw "Missing controller: $controller" }
        $controllerSource = [IO.File]::ReadAllText($controllerFile.FullName)
        if ($controllerSource -notmatch ('ActionName\("' + [regex]::Escape($action) + '"\)')) {
            throw "Missing action: $controller/$action ($($view.Name))"
        }
        $routeCount++
    }
}

$homeSource = [IO.File]::ReadAllText((Join-Path $projectRoot 'Views/Home/Index.cshtml'))
$layout = [IO.File]::ReadAllText((Join-Path $projectRoot 'Views/Shared/_Layout.cshtml'))
$anchorCount = 0
foreach ($anchor in [regex]::Matches($homeSource + $layout, 'href="#(?<id>[^"@]+)"')) {
    if ($homeSource -notmatch ('\bid="' + [regex]::Escape($anchor.Groups['id'].Value) + '"')) {
        throw "Missing home anchor: $($anchor.Groups['id'].Value)"
    }
    $anchorCount++
}
Write-Output "PASS: $assetCount local asset references; $routeCount literal MVC action references; $anchorCount home anchors."
Write-Output "PENDING: $dynamicCount contextual/dynamic routes, HTTP responses, external URLs and browser/mobile rendering."

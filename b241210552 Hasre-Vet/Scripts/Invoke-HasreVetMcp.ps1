param(
    [Parameter(Mandatory = $true)][uri]$BaseUrl,
    [Parameter(Mandatory = $true)][pscredential]$Credential,
    [ValidateSet('hayvanlarimi_listele', 'hizmetleri_listele', 'veterinerleri_listele', 'uygun_saatler', 'asi_takvimi', 'randevu_olustur')][string]$Tool,
    [string]$ArgumentsJson = '{}'
)

$ErrorActionPreference = 'Stop'
if ($BaseUrl.Scheme -ne 'https' -or $BaseUrl.UserInfo -or $BaseUrl.Query -or $BaseUrl.Fragment) {
    throw 'Geçerli bir HTTPS uygulama adresi kullanın.'
}
$baseAddress = $BaseUrl.AbsoluteUri.TrimEnd('/')
$toolArguments = $ArgumentsJson | ConvertFrom-Json
$headers = @{ Accept = 'application/json, text/event-stream' }
$protocolVersion = '2025-11-25'
$requestId = 0

function Invoke-McpRequest([string]$Method, $Parameters, [switch]$Notification) {
    $payload = @{ jsonrpc = '2.0'; method = $Method; params = $Parameters }
    if (-not $Notification) {
        $script:requestId++
        $payload.id = $script:requestId
    }
    $response = Invoke-WebRequest -UseBasicParsing -Uri "$baseAddress/mcp" -Method Post `
        -MaximumRedirection 0 -Headers $headers -ContentType 'application/json; charset=utf-8' `
        -Body ([System.Text.Encoding]::UTF8.GetBytes(($payload | ConvertTo-Json -Depth 20)))
    if ($Notification) { return }
    $json = $response.Content
    if ($response.Headers['Content-Type'] -like 'text/event-stream*') {
        $messages = @($json -split '\r?\n\r?\n' | ForEach-Object {
            $data = @($_ -split '\r?\n' | Where-Object { $_.StartsWith('data:') } | ForEach-Object { $_.Substring(5).TrimStart() })
            if ($data.Count) { ($data -join "`n") | ConvertFrom-Json }
        })
        $message = $messages | Where-Object { $_.id -eq $script:requestId } | Select-Object -First 1
    } else {
        $message = $json | ConvertFrom-Json
    }
    if (-not $message -or $message.id -ne $script:requestId) { throw 'MCP yanıtı eşleştirilemedi.' }
    if ($message.error) { throw $message.error.message }
    return $message.result
}

try {
    # Parola ve token yalnız bu sürecin belleğinde kalır; dosyaya/yapılandırmaya yazılmaz.
    $loginBody = @{ email = $Credential.UserName; password = $Credential.GetNetworkCredential().Password } | ConvertTo-Json
    $login = Invoke-RestMethod -Uri "$baseAddress/mcp-auth/token" -Method Post -MaximumRedirection 0 `
        -ContentType 'application/json; charset=utf-8' -Body ([System.Text.Encoding]::UTF8.GetBytes($loginBody))
    $loginBody = $null
    $headers.Authorization = "Bearer $($login.accessToken)"
    $login = $null
    $initialized = Invoke-McpRequest 'initialize' @{
        protocolVersion = $protocolVersion; capabilities = @{}
        clientInfo = @{ name = 'HasreVetPowerShell'; version = '1.0' }
    }
    $headers['MCP-Protocol-Version'] = $initialized.protocolVersion
    Invoke-McpRequest 'notifications/initialized' @{} -Notification
    if ($Tool) {
        $result = Invoke-McpRequest 'tools/call' @{ name = $Tool; arguments = $toolArguments }
        $result | ConvertTo-Json -Depth 20
        if ($result.isError) { throw 'Araç isteği reddedildi; randevu/erişim kurallarını kontrol edin.' }
    } else {
        Invoke-McpRequest 'tools/list' @{} | ConvertTo-Json -Depth 20
    }
} finally {
    $headers.Clear()
    $loginBody = $null
    $login = $null
    $Credential = $null
}

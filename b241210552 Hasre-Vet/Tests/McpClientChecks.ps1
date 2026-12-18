# Transport simulation only: no network, real credentials, server or database.
$ErrorActionPreference = 'Stop'
$clientPath = Join-Path $PSScriptRoot '../Scripts/Invoke-HasreVetMcp.ps1'
$mcpTestState = @{
    Requests = [System.Collections.Generic.List[object]]::new()
    Format = 'json'
    RejectTool = $false
    Logins = 0
}
$credential = [pscredential]::new('member@example.test', (ConvertTo-SecureString 'Fake-Test-Only!' -AsPlainText -Force))

function Assert-True($Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

function Invoke-RestMethod {
    param($Uri, $Method, $MaximumRedirection, $ContentType, $Body)
    $mcpTestState.Logins++
    Assert-True ($Uri -eq 'https://localhost:7443/mcp-auth/token') 'Wrong token endpoint.'
    Assert-True ($Method -eq 'Post' -and $MaximumRedirection -eq 0) 'Login must POST without redirects.'
    $login = [System.Text.Encoding]::UTF8.GetString($Body) | ConvertFrom-Json
    Assert-True ($login.email -eq 'member@example.test' -and $login.password -eq 'Fake-Test-Only!') 'Wrong login body.'
    return @{ accessToken = 'fake-test-token' }
}

function Invoke-WebRequest {
    param([switch]$UseBasicParsing, $Uri, $Method, $MaximumRedirection, $Headers, $ContentType, $Body)
    Assert-True ($Uri -eq 'https://localhost:7443/mcp') 'Wrong MCP endpoint.'
    Assert-True ($Method -eq 'Post' -and $MaximumRedirection -eq 0) 'MCP must POST without redirects.'
    Assert-True ($Headers.Authorization -eq 'Bearer fake-test-token') 'Bearer token missing.'
    Assert-True ($Headers.Accept -eq 'application/json, text/event-stream') 'Required Accept types missing.'
    $payload = [System.Text.Encoding]::UTF8.GetString($Body) | ConvertFrom-Json
    $mcpTestState.Requests.Add($payload)
    if ($payload.method -eq 'initialize') {
        Assert-True ($payload.params.protocolVersion -eq '2025-11-25') 'Protocol version missing.'
        $result = @{ protocolVersion = '2025-11-25'; serverInfo = @{ name = 'FakeTestServer'; version = '1' } }
    } else {
        Assert-True ($Headers['MCP-Protocol-Version'] -eq '2025-11-25') 'Negotiated version missing.'
        if ($payload.method -eq 'notifications/initialized') {
            Assert-True ($null -eq $payload.id) 'Notification must have no id.'
            return @{ Content = ''; Headers = @{} }
        }
        $result = @{ content = @(@{ type = 'text'; text = 'Kuduz' }); isError = $mcpTestState.RejectTool }
    }
    $json = @{ jsonrpc = '2.0'; id = $payload.id; result = $result } | ConvertTo-Json -Depth 20 -Compress
    if ($mcpTestState.Format -eq 'sse') {
        return @{ Content = "event: message`n`ndata: $json`n`n"; Headers = @{ 'Content-Type' = 'text/event-stream; charset=utf-8' } }
    }
    return @{ Content = $json; Headers = @{ 'Content-Type' = 'application/json' } }
}

$checks = 0
foreach ($responseFormat in @('json', 'sse')) {
    $mcpTestState.Format = $responseFormat
    $mcpTestState.Requests.Clear()
    $output = & $clientPath -BaseUrl 'https://localhost:7443' -Credential $credential
    Assert-True (($mcpTestState.Requests.method -join ',') -eq 'initialize,notifications/initialized,tools/list') 'Wrong listing handshake.'
    Assert-True (-not (($output -join '') -match 'fake-test-token|Fake-Test-Only!')) 'Credentials appeared in output.'
    $checks++
    foreach ($tool in @('uygun_saatler', 'asi_takvimi', 'randevu_olustur')) {
        $mcpTestState.Requests.Clear()
        $output = & $clientPath -BaseUrl 'https://localhost:7443' -Credential $credential -Tool $tool -ArgumentsJson '{"petId":7}'
        Assert-True (($mcpTestState.Requests.method -join ',') -eq 'initialize,notifications/initialized,tools/call') 'Wrong tool handshake.'
        $call = $mcpTestState.Requests[2]
        Assert-True ($call.params.name -eq $tool -and $call.params.arguments.petId -eq 7) 'Tool arguments lost.'
        Assert-True ((($output -join '') | ConvertFrom-Json).content[0].text -eq 'Kuduz') 'Tool result lost.'
        $checks++
    }
}
$mcpTestState.RejectTool = $true
$mcpTestState.Requests.Clear()
$rejected = $false
try { $null = & $clientPath -BaseUrl 'https://localhost:7443' -Credential $credential -Tool randevu_olustur } catch {
    $rejected = $_.Exception.Message -like '*randevu/eri*'
}
Assert-True ($rejected -and $mcpTestState.Requests.Count -eq 3) 'MCP tool errors must fail the client.'
$checks++
$mcpTestState.Requests.Clear()
$mcpTestState.Logins = 0
$rejected = $false
try { $null = & $clientPath -BaseUrl 'http://localhost:7443' -Credential $credential } catch { $rejected = $true }
Assert-True ($rejected -and $mcpTestState.Requests.Count -eq 0 -and $mcpTestState.Logins -eq 0) 'HTTP must be rejected before sending credentials or MCP requests.'
$checks++
Write-Output "PASS: $checks MCP client transport simulations (not live HTTP/server tests)."

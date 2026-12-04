# Dot-source a partir de Projeto/backend:  . ../scripts/Carregar-Env-Local.ps1
# Carrega sem imprimir valores e troca somente os hosts de contêiner por localhost.
$caminhoEnv = Join-Path $PSScriptRoot '../.env'
if (-not (Test-Path $caminhoEnv)) {
    throw "Arquivo .env ausente. Copie .env.example para .env na raiz do Projeto."
}

foreach ($linha in Get-Content $caminhoEnv) {
    if ($linha -match '^\s*#' -or $linha -notmatch '=') { continue }
    $partes = $linha.Split('=', 2)
    [Environment]::SetEnvironmentVariable($partes[0].Trim(), $partes[1], 'Process')
}

$env:ConnectionStrings__Postgres = $env:ConnectionStrings__Postgres.Replace('Host=postgres', 'Host=localhost')
$env:RabbitMQ__Host = 'localhost'
$env:Smtp__Host = 'localhost'
Write-Host 'Variáveis locais carregadas (PostgreSQL/RabbitMQ/SMTP em localhost).'

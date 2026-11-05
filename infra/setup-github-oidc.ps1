<#
.SYNOPSIS
    Creates the identity GitHub Actions uses to deploy the API to Azure, without stored passwords.

.DESCRIPTION
    Requires Azure CLI and "az login". Prints the values to add in the GitHub repository settings.
#>
param(
    [string] $ResourceGroup = 'rg-focuspoints-prod',
    [string] $Repository = 'DawidJankowski00/FocusPointsApp',
    [string] $DisplayName = 'FocusPoints-GitHub-Deploy'
)

$ErrorActionPreference = 'Stop'

$account = az account show | ConvertFrom-Json
$scope = (az group show --name $ResourceGroup | ConvertFrom-Json).id

$app = az ad app create --display-name $DisplayName | ConvertFrom-Json
az ad sp create --id $app.appId | Out-Null

$credential = @{
    name      = 'github-main'
    issuer    = 'https://token.actions.githubusercontent.com'
    subject   = "repo:${Repository}:ref:refs/heads/main"
    audiences = @('api://AzureADTokenExchange')
} | ConvertTo-Json -Compress

$credentialFile = New-TemporaryFile
try {
    Set-Content -Path $credentialFile -Value $credential -Encoding ascii
    az ad app federated-credential create --id $app.id --parameters "@$credentialFile" | Out-Null
}
finally {
    Remove-Item $credentialFile
}

az role assignment create --assignee $app.appId --role 'Website Contributor' --scope $scope | Out-Null

Write-Host "Add these in GitHub: Settings > Secrets and variables > Actions > Secrets"
Write-Host "  AZURE_CLIENT_ID       = $($app.appId)"
Write-Host "  AZURE_TENANT_ID       = $($account.tenantId)"
Write-Host "  AZURE_SUBSCRIPTION_ID = $($account.id)"
Write-Host "And under the Variables tab:"
Write-Host "  AZURE_FUNCTIONAPP_NAME = <functionAppName output of the Bicep deployment>"

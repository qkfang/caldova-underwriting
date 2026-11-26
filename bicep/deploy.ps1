az group create --name 'rg-caldova-underwriting' --location 'eastus2'

az deployment group create --name 'caldova-underwriting-deploy' --resource-group 'rg-caldova-underwriting' --template-file './main.bicep' --parameters './main.bicepparam'

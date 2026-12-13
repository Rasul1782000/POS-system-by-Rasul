
provider "azurerm" {
    features {}

        environment = var.use_floci ? "stack" : var.azure_environment

      use_cli                         = var.use_floci ? false : true
  resource_provider_registrations = var.use_floci ? "none" : var.resource_provider_registrations

      metadata_host = var.use_floci ? var.metadata_host : null

        subscription_id = var.use_floci ? var.subscription_id : (var.real_subscription_id != "" ? var.real_subscription_id : null)
  tenant_id       = var.use_floci ? var.tenant_id : (var.real_tenant_id != "" ? var.real_tenant_id : null)

        client_id     = var.use_floci ? var.client_id : (var.use_service_principal && var.client_id != "" ? var.client_id : null)
  client_secret = var.use_floci ? var.client_secret : (var.use_service_principal && var.client_secret != "" ? var.client_secret : null)
}

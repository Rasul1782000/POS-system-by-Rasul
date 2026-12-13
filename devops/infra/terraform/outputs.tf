locals {
  floci_base_url    = "http://"
  floci_tls_warning = var.floci_tls_enabled ? "" : " WARNING: FLOCI_AZ_TLS_ENABLED is false; azurerm cloud discovery over HTTPS will fail."
}

output "resource_group_name" {
  description = "Name of the resource group holding the POS infrastructure."
  value       = azurerm_resource_group.main.name
}

output "resource_group_id" {
  description = "Resource ID of the resource group."
  value       = azurerm_resource_group.main.id
}

output "vnet_id" {
  description = "Resource ID of the virtual network."
  value       = azurerm_virtual_network.main.id
}

output "subnet_id" {
  description = "Resource ID of the application subnet."
  value       = azurerm_subnet.app.id
}

output "network_security_group_id" {
  description = "Resource ID of the NSG associated with the application subnet."
  value       = azurerm_network_security_group.app.id
}

output "storage_account_name" {
  description = "Lowercase, sanitized storage account name (max 24 characters)."
  value       = azurerm_storage_account.main.name
}

output "storage_blob_endpoint" {
  description = "Blob data-plane endpoint. With floci this is an emulator-hostname that may be local-only; see README.md."
  value       = azurerm_storage_account.main.primary_blob_endpoint
}

output "redis_hostname" {
  description = "Hostname of the optional Redis cache, or null when enable_redis = false."
  value       = var.enable_redis ? azurerm_redis_cache.main[0].hostname : null
}

output "container_registry_login_server" {
  description = "Login server of the optional container registry, or null when enable_container_registry = false."
  value       = var.enable_container_registry ? azurerm_container_registry.main[0].login_server : null
}

output "floci_metadata_endpoint_note" {
  description = "How the azurerm provider discovers the cloud when floci is the target."
  value       = var.use_floci ? "Cloud discovery: https:///metadata/endpoints; TLS CA: /_floci/tls-cert" : "Not using floci: azurerm targets the '' Azure cloud."
}

output "floci_reset_endpoint_note" {
  description = "How to wipe all floci emulator state between test runs."
  value       = var.use_floci ? "Reset all emulator state: POST /_floci/state/reset (deprecated alias: POST /_admin/reset)" : "Not applicable when targeting real Azure."
}

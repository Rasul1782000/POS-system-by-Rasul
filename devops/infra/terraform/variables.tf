
variable "use_floci" {
  description = "Target the local floci-az Azure emulator instead of real Azure."
  type        = bool
  default     = true
}

variable "metadata_host" {
  description = "Hostname[:port] of the Azure metadata service for cloud discovery."
  type        = string
  default     = "localhost:4577"

  validation {
    condition     = can(regex("^[A-Za-z0-9._-]+(:[0-9]+)?$", var.metadata_host))
    error_message = "metadata_host must be a hostname or host:port without a URL scheme (for example localhost:4577)."
  }
}

variable "location" {
  description = "Azure region used for all regional resources."
  type        = string
  default     = "eastus"
}

variable "prefix" {
  description = "Short prefix for all resource names."
  type        = string
  default     = "pos-system-rasul"

  validation {
    condition     = can(regex("^[a-z][a-z0-9-]*$", var.prefix))
    error_message = "prefix must start with a lowercase letter and contain only lowercase letters, digits and hyphens."
  }
}

variable "environment" {
  description = "Environment suffix for all resource names."
  type        = string
  default     = "dev"

  validation {
    condition     = can(regex("^[a-z][a-z0-9-]*$", var.environment))
    error_message = "environment must start with a lowercase letter and contain only lowercase letters, digits and hyphens."
  }
}

variable "tags" {
  description = "Tags applied to taggable resources."
  type        = map(string)
  default = {
    project    = "pos-system-rasul"
    managed_by = "terraform"
  }
}


variable "address_space" {
  description = "Address space of the virtual network."
  type        = list(string)
  default     = ["10.20.0.0/16"]
}

variable "subnet_prefix" {
  description = "CIDR of the application subnet. Must be inside var.address_space."
  type        = string
  default     = "10.20.1.0/24"
}

variable "storage_allowed_ip_addresses" {
  description = "Public IP addresses allowed to access storage; empty denies all public IPs."
  type        = list(string)
  default     = []
}

variable "storage_allowed_subnet_ids" {
  description = "Subnet resource IDs allowed to access storage; configure a Microsoft.Storage service endpoint on each subnet."
  type        = list(string)
  default     = []
}


variable "enable_redis" {
  description = "Provision Redis cache (off by default)."
  type        = bool
  default     = false
}

variable "redis_capacity" {
  description = "Capacity (size) of the Redis cache."
  type        = number
  default     = 1
}

variable "redis_family" {
  description = "Redis SKU family: C (Basic/Standard) or P (Premium)."
  type        = string
  default     = "C"

  validation {
    condition     = contains(["C", "P"], var.redis_family)
    error_message = "redis_family must be C or P."
  }
}

variable "redis_sku_name" {
  description = "Redis SKU: Basic, Standard or Premium."
  type        = string
  default     = "Basic"

  validation {
    condition     = contains(["Basic", "Standard", "Premium"], var.redis_sku_name)
    error_message = "redis_sku_name must be Basic, Standard or Premium."
  }
}

variable "enable_container_registry" {
  description = "Provision ACR for Docker image storage (on by default)."
  type        = bool
  default     = true
}

variable "container_registry_sku" {
  description = "SKU for the container registry: Basic, Standard, Premium."
  type        = string
  default     = "Basic"

  validation {
    condition     = contains(["Basic", "Standard", "Premium"], var.container_registry_sku)
    error_message = "container_registry_sku must be Basic, Standard or Premium."
  }
}


variable "azure_environment" {
  description = "Azure cloud to use when use_floci = false."
  type        = string
  default     = "public"

  validation {
    condition     = contains(["public", "usgovernment", "china", "german"], var.azure_environment)
    error_message = "azure_environment must be one of public, usgovernment, china, german."
  }
}

variable "real_subscription_id" {
  description = "Subscription ID for real Azure (used only when use_floci = false)."
  type        = string
  default     = ""
}

variable "real_tenant_id" {
  description = "Tenant ID for real Azure (used only when use_floci = false)."
  type        = string
  default     = ""
}

variable "use_service_principal" {
  description = "When targeting real Azure, use client_id/client_secret instead of CLI."
  type        = bool
  default     = false
}

variable "resource_provider_registrations" {
  description = "Provider auto-registration for real Azure. Forced to 'none' when use_floci = true."
  type        = string
  default     = "core"

  validation {
    condition     = contains(["none", "core", "extended", "all"], var.resource_provider_registrations)
    error_message = "resource_provider_registrations must be one of none, core, extended, all."
  }
}
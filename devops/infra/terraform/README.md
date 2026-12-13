# Terraform Infrastructure
POS infrastructure using Terraform and floci-az Azure emulator.
By default targets local emulator (not real Azure).
See main.tf for resources, variables.tf for inputs.

Security defaults restrict HTTPS ingress to the virtual network and deny storage
network access. To grant storage access, explicitly configure
`storage_allowed_ip_addresses` and/or `storage_allowed_subnet_ids`; subnet access
requires the `Microsoft.Storage` service endpoint.

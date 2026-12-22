locals {
  interview_env = "interview"
}

data "azurerm_resource_group" "shared" {
  name = "rg-${var.prefix}-${var.base_env}"
}

data "azurerm_service_plan" "shared" {
  name                = "asp-${var.prefix}-${var.base_env}"
  resource_group_name = data.azurerm_resource_group.shared.name
}

data "azurerm_mssql_server" "shared" {
  name                = "sql-${var.prefix}-${var.base_env}"
  resource_group_name = data.azurerm_resource_group.shared.name
}

resource "azurerm_mssql_database" "interview" {
  name           = "sqldb-${var.prefix}-${local.interview_env}"
  server_id      = data.azurerm_mssql_server.shared.id
  sku_name       = "Basic"
  max_size_gb    = 2
  zone_redundant = false
}

resource "azurerm_linux_web_app" "interview" {
  name                = "app-${var.prefix}-api-${local.interview_env}"
  location            = data.azurerm_resource_group.shared.location
  resource_group_name = data.azurerm_resource_group.shared.name
  service_plan_id     = data.azurerm_service_plan.shared.id

  site_config {
    application_stack { dotnet_version = "10.0" }
    always_on = false
  }

  app_settings = merge(
    {
      ASPNETCORE_ENVIRONMENT               = "Production"
      ConnectionStrings__DefaultConnection = "Server=tcp:${data.azurerm_mssql_server.shared.fully_qualified_domain_name},1433;Initial Catalog=${azurerm_mssql_database.interview.name};Persist Security Info=False;User ID=${var.sql_admin_login};Password=${var.sql_admin_password};MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
      Authentication__Authority            = var.authentication_authority
      Authentication__Audience             = var.authentication_audience
    },
    { for i, origin in var.allowed_origins : "Cors__AllowedOrigins__${i}" => origin }
  )

  https_only = true
}

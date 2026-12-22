resource "azurerm_resource_group" "rg" {
  name     = "rg-${var.prefix}-${var.env}"
  location = var.location
  tags     = { app = var.prefix, env = var.env }
}

resource "azurerm_service_plan" "plan" {
  name                = "asp-${var.prefix}-${var.env}"
  location            = azurerm_resource_group.rg.location
  resource_group_name = azurerm_resource_group.rg.name
  os_type             = "Linux"
  sku_name            = "B1" # Destroy after interview to keep cost < $1
}

resource "azurerm_linux_web_app" "api" {
  name                = "app-${var.prefix}-api-${var.env}"
  location            = azurerm_resource_group.rg.location
  resource_group_name = azurerm_resource_group.rg.name
  service_plan_id     = azurerm_service_plan.plan.id

  site_config {
    application_stack { dotnet_version = "10.0" }
    always_on = false
  }

  app_settings = merge(
    {
      ASPNETCORE_ENVIRONMENT               = var.env
      ConnectionStrings__DefaultConnection = "Server=tcp:${azurerm_mssql_server.sql.fully_qualified_domain_name},1433;Initial Catalog=${azurerm_mssql_database.sql.name};Persist Security Info=False;User ID=${var.sql_admin_login};Password=${var.sql_admin_password};MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
      Authentication__Authority            = var.authentication_authority
      Authentication__Audience             = var.authentication_audience
    },
    { for i, origin in var.allowed_origins : "Cors__AllowedOrigins__${i}" => origin }
  )

  https_only = true
}

resource "azurerm_mssql_server" "sql" {
  name                         = "sql-${var.prefix}-${var.env}"
  resource_group_name          = azurerm_resource_group.rg.name
  location                     = azurerm_resource_group.rg.location
  version                      = "12.0"
  administrator_login          = var.sql_admin_login
  administrator_login_password = var.sql_admin_password
  minimum_tls_version          = "1.2"

  public_network_access_enabled = true
}

resource "azurerm_mssql_database" "sql" {
  name           = "sqldb-${var.prefix}-${var.env}"
  server_id      = azurerm_mssql_server.sql.id
  sku_name       = "Basic"
  max_size_gb    = 2
  zone_redundant = false
}

resource "azurerm_mssql_firewall_rule" "azure_services" {
  name             = "AllowAzureServices"
  server_id        = azurerm_mssql_server.sql.id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}
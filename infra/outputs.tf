output "api_url" {
  value = "https://${azurerm_linux_web_app.api.default_hostname}"
}

output "sql_fqdn" {
  value = azurerm_mssql_server.sql.fully_qualified_domain_name
}

output "resource_group_name" {
  value = azurerm_resource_group.rg.name
}

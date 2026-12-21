output "api_url" {
  value = "https://${azurerm_linux_web_app.interview.default_hostname}"
}

output "database_name" {
  value = azurerm_mssql_database.interview.name
}

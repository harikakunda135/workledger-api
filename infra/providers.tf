terraform {
  required_version = ">= 1.9"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.0"
    }
  }

  # backend "azurerm" {
  #   resource_group_name  = "rg-terraform-state"
  #   storage_account_name = "<storage-account-name>"
  #   container_name       = "tfstate"
  #   key                  = "workledger.tfstate"
  # }
}

provider "azurerm" {
  features {}
}

# GVAL CarLoc

Application de gestion de location de véhicules (WPF, .NET 8, MySQL).

## Prérequis

- Windows
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- MySQL / MariaDB (ex. WAMP)

## Configuration

1. Copier `src/GVAL.CarLoc/appsettings.example.json` vers `appsettings.json` si besoin.
2. Adapter la chaîne de connexion MySQL dans `appsettings.json`.

## Lancer l’application

```powershell
cd src\GVAL.CarLoc
dotnet run
```

À la première connexion, personnaliser identifiant et mot de passe dans **Mon compte**.

## Publication / installeur

Voir les commentaires dans `installer/GVAL_CarLoc.iss` (Inno Setup).

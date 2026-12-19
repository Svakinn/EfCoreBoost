# EfCore.Boost.Template.Simple

This is a project template for **EfCore.Boost**, providing a clean, production-oriented starting point for database-backed applications using Entity Framework Core.

EfCore.Boost extends EF Core with a structured Unit of Work and Repository pattern, multi-database support (SQL Server, PostgreSQL, MySQL), and conventions that promote consistent, maintainable, and vendor-neutral data access.

The template generates two related projects (**BoostX.Model** and **BoostX.Migrate**) that are intended to be added to an existing solution.

To get a full-blown solution with all the features, use the `EfCore.Boost.Template.Simple.Solution` template instead.

```powershell
dotnet new boostsimple -n YourProjectName
```
This will create the two projects in a new folder, after which you can open the folder as a solution or manually add the projects to an existing solution.

## Features

- **BoostX.Model**: Contains the `DbContext`, entity models, and Unit of Work logic.
- **BoostX.Migrate**: A console utility for database schema management, multi-provider migrations (SQL Server, PostgreSQL, MySQL), and seed data management.
- Pre-configured patterns for schema names, normalized `DbContext` naming, and SQL deployment script generation.
- The complete EfCore.Boost AI coding skill, generated with the project.

## AI-assisted development

The .NET 10 template includes the project-local EfCore.Boost skill at `.agents/skills/efcore-boost/`. It guides AI coding agents in database design, provider-aware mappings, data access, migrations and verification. Open the generated project in Codex and ask it to use the skill to implement your application. For Claude Code and other agents, see the [AI skills guide](https://github.com/Svakinn/EfCoreBoost/blob/net10/docs/AISkills.md) for setup and invocation.

> Use the EfCore.Boost skill to generate the data access layer for a rental business. Use PostgreSQL as the database.

## Getting Started

To install the template from NuGet:
```powershell
dotnet new install EfCore.Boost.Template.Simple
```

To create a new project:
```powershell
dotnet new boostsimple -n YourProjectName
```

Create with explicit DbContext and schema configuration:
```powershell
dotnet new boostsimple -n YourProjectName --Schema YourSchemaName --Context YourDbContextName
```

Example:
```powershell
dotnet new boostsimple -n SalesCtx --Schema sales --Context DbSalesContext
```

For more details on usage, see the `readme.md` file in the root folder of the generated project.

## About EfCore.Boost

EfCore.Boost is an extension library for Entity Framework Core focused on structured data access and cross-database support.

- 📦 NuGet: https://www.nuget.org/packages/EfCore.Boost
- 📚 Documentation & source: https://github.com/Svakinn/EfCoreBoost

EfCore.Boost provides:
- Unit of Work and Repository patterns out of the box
- Multi-provider support (SQL Server, PostgreSQL, MySQL)
- Convention-based model configuration
- Integrated support for views, routines, and bulk operations

For deeper architectural details and advanced scenarios, refer to the official documentation.

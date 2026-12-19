# Using EfCore.Boost with AI Coding Agents

EfCore.Boost provides a skill that gives AI coding agents knowledge of the library, practical workflows and an intentionally opinionated approach to database and application-facing data access design.

It is particularly valuable for developers who are new to database architecture. An agent can follow a coherent set of practices covering the model, units of work, migrations, deployment and tests. Experienced developers can use the same technical expertise while directing the agent to follow their own architectural preferences.

The [design philosophy](./DesignPhilosophy.md) describes the rationale and trade-offs behind the preferred patterns, including the architecture and multi-provider migration workflow of the Boost templates.

## What the skill contains

The [EfCore.Boost skill](../.agents/skills/efcore-boost/SKILL.md) is a collection of instructions, focused references and example assets.

It covers the following development tasks.

- Choosing and adapting the Simple and Simple Solution templates.
- Designing entities, keys, relationships, constraints and provider-aware mappings.
- Working with DbContexts, repositories, units of work, dependency injection and transactions.
- Building application-facing read and write interfaces, SQL views, routines and OData queries.
- Managing database creation, migrations, deployment scripts and seed data for SQL Server, PostgreSQL and MySQL.
- Reviewing existing projects, verifying schema compatibility, testing and troubleshooting.

The skill directs the agent to inspect the project's target framework, resolved packages, provider configuration and existing architecture before implementing changes. Its technical guidance is version-sensitive, so the agent should confirm APIs and behavior against the packages actually used by the application.

## Install the skill

The canonical skill directory in the EfCore.Boost repository is `.agents/skills/efcore-boost/`. Obtain the complete folder from a repository revision compatible with the version of EfCore.Boost your application uses. For new projects, use the latest stable compatible release and check which skill revision is available for it.

You can install the skill before you have an application or solution. Start with the directory where you intend to create the application. For Codex, copy the whole `efcore-boost` directory into `.agents/skills/` in that directory. The layout should resemble this.

```text
MyApplication/
  .agents/
    skills/
      efcore-boost/
        SKILL.md
        references/
        assets/
        agents/
```

You can also place the folder in `~/.agents/skills/` (under your user home directory) if you want it available across projects. A project-scoped copy lets a team version its skill alongside its application and choose a compatible revision. Use a single discovered copy for the project to avoid ambiguity.

Starting with the 10.0.8 Simple and Simple Solution template packages, the generated .NET 10 project or solution already contains the complete skill. Open the generated root in Codex to use the included copy directly.

For Claude Code, copy the same complete skill folder into `.claude/skills/` in the project directory or `~/.claude/skills/` for personal use across projects. See the [Claude Code skill documentation](https://code.claude.com/docs/en/skills) for skill discovery and invocation.

If your agent uses a different skill discovery location, follow that agent's installation instructions. The Boost skill is self-contained and can be used with a package-based application. A separate copy of the EfCore.Boost source tree is unnecessary after installation.

Start the agent in your application folder and confirm that the `efcore-boost` skill is available. Restart the agent if it does not discover the new folder. See the [Codex skill documentation](https://learn.chatgpt.com/docs/build-skills) for local discovery and invocation details.

## Using the skill

An agent can select the skill when the task is relevant. To explicitly invoke it, use `$efcore-boost` in Codex or `/efcore-boost` in Claude Code. You can also ask the agent to use the EfCore.Boost skill by name. The following prompt works for a developer who wants the recommended approach.

> Use the EfCore.Boost skill to build an inventory application with a Web API. Use the recommended Boost architecture, including migrations, seed data and integration tests. Target SQL Server and PostgreSQL. Explain the main design decisions as we go.

When starting from scratch, the skill recommends a suitable template based on the kind of application you intend to build. Both templates contain working examples that the agent should replace with the actual application model and data. The generated migration files and deployment SQL must match the selected database providers and model.

You can also use the skill to extend an existing application, review a schema, investigate provider differences or solve a problem with one of the library's features.

## Directing architectural preferences

The skill includes the author's preferred practices as defaults. Your application requirements and architectural preferences take precedence over those defaults. Existing project conventions, deployed database contracts and public interfaces also guide how the agent applies the skill.

You can specify preferences for key types, timestamp policies, Fluent mapping, context boundaries, migrations, provider support, seed data and testing. The agent should recognize supported alternatives and carry them through the implementation. If a decision affects portability, schema compatibility or another material technical constraint, the agent should explain the trade-off in context.

### Example prompts

**Use the library with your own architecture**

> Use the EfCore.Boost skill for the database layer. Follow our existing Clean Architecture solution and configure all persistence mappings using Fluent API. Keep our GUID primary keys and single DbContext. Use the Boost repository and transaction capabilities that fit this design.

**Build an application with a chosen database**

> Build a web application for an equipment rental business. Staff should be able to manage equipment, customers and rentals, and customers should be able to view their own rentals. Use the EfCore.Boost skill to generate the data access layer. Use PostgreSQL as the database.

**Choose a different change-tracking and seed strategy**

> Use the EfCore.Boost skill to add a new set of tables. Our application tracks changes only for replicated tables, so add LastChanged to those tables. Continue using our existing seed data pipeline.

**Review a project against the intended requirements**

> Use the EfCore.Boost skill to review our existing model and data access. Preserve our schema, key strategy and context organization. Identify actual correctness and compatibility issues, and distinguish any optional design improvements.

You can keep recurring decisions in your application's own agent instructions, such as `AGENTS.md` in a Codex project. This lets the agent use the Boost skill while consistently applying your team's conventions to future tasks.

## Updating or removing the skill

When updating the Boost packages, check for a compatible skill revision. Review local customizations and replace the complete installed `efcore-boost` folder with the selected revision so its instructions, references and assets stay in sync. When a project-scoped copy is used, review and commit the update with the rest of the project changes.

To remove the skill, remove its folder from the location where you installed it. The library, templates and generated application source can be used independently of the skill.

For manual development, the [documentation hub](./readme.md) provides the model building, data access, migration and integration guides.

# 0007. SQL Server, a declared collation, and a guard on database names

- Status: accepted (implemented; the guard's test sees it refuse foreign and development names)
- Date: 2026-12-14

## Context

The API uses EF Core with SQL Server. The development server is a shared SQL Server 2019 instance that already holds
databases of other projects, and the account that runs the project can create and drop any database on it. One wrong
name in a test fixture's `DROP DATABASE` would delete someone else's data. The instance default collation is a legacy
one (`SQL_Latin1_General_CP850_CI_AS`), which another server would not share.

## Decision

- **Any SQL Server 2019 or later.** The default connection string points to the local default instance with integrated
  security; `ConnectionStrings__Default` replaces it for another server ([database](../database.md#where-it-runs)).
- **Every database name starts with `asistente_documental`**: the development database, any extra development copies
  (`asistente_documental_<suffix>`), and `asistente_documental_test` for the tests.
- **The model declares its collation**, `Latin1_General_100_CI_AI` (case and accent insensitive), so titles, emails and
  filters compare the same way on any server. Search does not depend on it
  ([ADR 0001](0001-keyword-search-bm25-in-sql-server.md)).
- **The test fixture refuses to create or drop a database whose name does not start with
  `asistente_documental_test`.** The check reads the name from the connection string actually in use, runs before any
  `EnsureCreated`, `EnsureDeleted` or `Migrate`, and throws with the offending name.
- Migrations are added one at a time, never in parallel branches, because EF keeps a single model snapshot file.

## Consequences

- Cloning and running needs a SQL Server, not a container or a cloud service; Express or LocalDB also work by changing
  the connection string.
- A misconfigured test run fails loudly instead of touching another database.
- **It does not guarantee** safety outside the test fixture: `dotnet ef database drop` or a manual script can still
  target any database the account can reach. The guard protects the code path the tests run, nothing more.
- **Not verified yet:** that EF Core connects with integrated security and `TrustServerCertificate=True` (first
  migration), and that the guard refuses a wrong name (a test sees it fail).

## Alternatives considered

- **LocalDB only:** simpler for one person, but the full instance was the requested target and LocalDB is a single
  user's private engine; it stays possible through the connection string.
- **SQLite for tests:** faster, but a different engine from the one in use; collation and SQL behaviour would differ.
- **Inheriting the instance collation:** behaviour would change from server to server.
- **Trusting the connection string without a guard:** relies on nobody ever pasting the wrong name.

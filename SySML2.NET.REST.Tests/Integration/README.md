# Live-server integration scenario

`PsmApiClientIntegrationTestFixture` runs the REST client against any Systems Modeling API server. Its expectations come from the OpenAPI document `Resources/ptc-25-02-30.json` and the Systems Modeling API and Services specification, never from one server's behaviour. The fixture is `[Category("Integration")]`, so CI skips it.

## Settings

| Environment variable | Meaning |
|---|---|
| `SYSML2_API_BASE_ADDRESS` | Absolute base address of the server. When unset or unreachable, the fixture is ignored. |
| `SYSML2_API_CONFORMANCE` | Comma-separated conformance points the server claims (Clause 2): `ProjectService`, `ProjectServiceRead`, `ElementNavigationService`, `ProjectDataVersioningService`, `ProjectDataVersioningServiceRead`, `QueryService`, `QueryServiceRead`, `ExternalRelationshipService`, `ProjectUsageService`, `ProjectUsageServiceRead`, `Meta` (the datatype operations). Claiming a whole service also claims its read conformance. When unset, every point is claimed. A test that needs an unclaimed point is ignored. |
| `SYSML2_API_SEED_PROJECT` | Identifier of a project whose default branch head is a single commit holding `Data/seed.sysml`. When unset, the fixture creates a project and commits the seed model itself, which needs `ProjectService` and `ProjectDataVersioningService`. |

The seed model is a package `'SysML2.NET seed'` owning a part definition `Vehicle`. In a pre-seeded project, the fixture finds these elements by name, so the server may assign its own identifiers.

## A server with full read/write conformance

```bash
SYSML2_API_BASE_ADDRESS=<base address> \
  dotnet test SySML2.NET.REST.Tests --filter "FullyQualifiedName~PsmApiClientIntegrationTestFixture"
```

## A read-only server, for example Eclipse SysON

1. Start the server: `docker compose up` with the `docker-compose.yml` of the SysON release.
2. Create a project and load `Data/seed.sysml` into it using the server's own import, outside the API (the SysON web application, or the SysON `import_sysml_file.py` recipe).
3. Run the scenario with the conformance points the server claims:

```bash
SYSML2_API_BASE_ADDRESS=http://localhost:8080/api/rest \
SYSML2_API_SEED_PROJECT=<project id> \
SYSML2_API_CONFORMANCE=ProjectServiceRead,ElementNavigationService,ProjectDataVersioningServiceRead \
  dotnet test SySML2.NET.REST.Tests --filter "FullyQualifiedName~PsmApiClientIntegrationTestFixture"
```

A failing test is a question for the specification: either the client or the server diverges. Client divergences are filed as SysML2.NET issues; server divergences are reported to the server's project.

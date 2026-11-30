<br>
<br>
<br>
 
<p align="center">
 <img width="100px" src="https://www.seekpng.com/png/full/419-4199738_final-product-image-isometric-car-illustration-png.png" align="center" alt="GitHub Readme Stats" />
 <h2 align="center">RENTAR (RENT CAR) - BACKEND</h2>

 <p align="center">Rentar 'Backend' project with C# - ASP.NET Core</p>
 <p align="center">Click for <a href="https://github.com/sezRR/rent-a-car-front-end">The Frontend</a></p>
</p>



<br>
<br>
<br>
<br>
<br>



# RENTAR BACKEND

<br>

**Getting Started**

Requirements: .NET 10 SDK, Docker.

```bash
# 1. start PostgreSQL (defaults: rentar/rentar/rentar on port 5432, override via .env), Redis (port 6379, password
#    rentar), and the Aspire dashboard, which shows the API's telemetry at http://localhost:18888
docker compose up -d

# 2. run the API - in Development it applies every module's pending migrations on startup
dotnet run --project src/Bootstrapper/Rentar.Api
```

Connection string lives in `src/Bootstrapper/Rentar.Api/appsettings.json` under `ConnectionStrings:RentarDb`, and can be
overridden with the `ConnectionStrings__RentarDb` environment variable. A host with neither refuses to start. Only
`dotnet ef` falls back to the docker-compose defaults when it finds no connection string.
Redis, the cache's shared level, is reached through `ConnectionStrings:Redis` (`ConnectionStrings__Redis`), set only in
`appsettings.Development.json`. Without it a host still starts, caching in its own memory only, which suits a single
host; hosts that run side by side need it, or one host's changes stay hidden behind the others' cached answers.
The browser origins CORS allows are listed under `Cors:AllowedOrigins` (the Angular dev server,
`http://localhost:4200`, by default).

The JWT signing key, `TokenOptions:SecurityKey`, is only in `appsettings.Development.json`. Every other environment
must be given its own key of at least 32 bytes, e.g. through the `TokenOptions__SecurityKey` environment variable or a
secret store; without one the host refuses to start. Token expirations are answered in UTC.

**Rate limiting**

Each client may send `RateLimiting:PermitLimit` requests (100) to the versioned API in each `RateLimiting:Window` (a
minute, counted from its first request); the rest are refused with `429 Too Many Requests` and a `Retry-After` header,
a problem for v2 and the `{ success, message, data }` body for v1. A client is the signed-in user, or else the address
the request came from (an IPv6 address by its /64 network). Health checks, the API reference and static files are not
limited, and `RateLimiting:Enabled=false` turns it off. Behind a reverse proxy every request comes from the proxy's
address, so anonymous clients would share one limit: configure ASP.NET Core's forwarded headers for the proxies you
trust first, since trusting `X-Forwarded-For` from anyone lets a client pick a new address with every request.

**Health and telemetry**

`GET /health/live` answers `200 Healthy` while the process serves requests and checks nothing else; `GET /health/ready`
answers `200 Healthy` only while the database is reachable, and `503 Unhealthy` otherwise. Neither needs a token or is
gated by maintenance, so they suit liveness and readiness probes.

The host records OpenTelemetry logs, metrics (ASP.NET Core, HTTP client, .NET runtime, Npgsql, FusionCache) and traces
(requests other than the health probes, outgoing HTTP calls, database commands, cache operations). It exports them over
OTLP only when a collector is configured with the standard variables, e.g.
`OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317`. The service is named `Rentar.Api`. The `Rentar.Api` launch profile,
which `dotnet run` uses, sets that endpoint, and `docker compose up -d` starts the .NET Aspire dashboard listening on
it, so locally the traces, metrics and logs show up at http://localhost:18888. The dashboard is bound to localhost and
secured: the page asks for the login token it prints at start (`docker compose logs aspire-dashboard`), OTLP only
accepts the API key the launch profile sends (`OTEL_EXPORTER_OTLP_HEADERS`, overridable with `OTLP_API_KEY` in `.env`),
and its telemetry HTTP API is off. Tests start their hosts without the launch profile, so they export nothing.

**Development sample data**

Starting the API in `Development` migrates the database, then seeds a small demo dataset. Other environments never
seed, even if the flag is enabled. To opt out locally, set `Database:SeedOnStartup` to `false` in
`src/Bootstrapper/Rentar.Api/appsettings.Development.json`, or set `Database__SeedOnStartup=false`.

All three demo accounts use **`Passw0rd!`** (local development only):

| Email | Demo role |
|-------|-----------|
| `owner@rentar.local` | Owner of **Rentar Demo**, with all company permissions |
| `member@rentar.local` | Company member and customer |
| `renter@rentar.local` | Personal customer, not attached to a company |

The dataset includes three brands and colors, four cars with default images, the company's predefined roles and
employees, two customer scores, and two confirmed sample rentals (one past, one upcoming when first seeded).
Sample rentals are demo history: they publish no events and do not charge the payment gateway.

Each module seeds only its own schema. Runs are transactional and serialized across simultaneous startups; rerunning
fills missing demo data without resetting existing passwords, prices or bookings. Startup does not continually add
new rental date windows. If `Database:MigrateOnStartup` is disabled, apply migrations before enabling seeding.

Migrating on startup is controlled by `Database:MigrateOnStartup` (on in `appsettings.Development.json`, off otherwise).
To migrate by hand instead:

```bash
dotnet tool restore
# alphabetical, as on startup: Findeks has to run before Identity (see the upgrade notes below)
for module in Companies Customers Findeks Fleet Identity Payments Rentals; do
  project=src/Modules/$module/Rentar.Modules.$module.Infrastructure
  dotnet ef database update --project $project --startup-project $project
done
```

Adding a migration after changing a module's entities (e.g. Fleet):

```bash
project=src/Modules/Fleet/Rentar.Modules.Fleet.Infrastructure
dotnet ef migrations add <Name> --project $project --startup-project $project --output-dir Persistence/Migrations
```

> Upgrading a database created before the modular monolith: its tables live in `public` and are not moved.
> Recreate it (`docker compose down -v && docker compose up -d`) so each module creates its own schema.

> Upgrading a database from before the relationships were mapped: the `AddFleetRelationships` and
> `AddUserOperationClaimsManyToMany` migrations add foreign keys and a unique index on `Users.Email`, so they stop on
> rows that break them: car images of a deleted car, cars whose brand or color is gone, users sharing an email, or a
> claim granted to a user twice. Fix or delete those rows first. Required text columns that hold `NULL` are set to `''`.

> Upgrading a database from before ratings moved to Findeks: `OneCustomerPerUserWithoutCompanyName` drops
> `Customers.CompanyName` and makes `Customers.UserId` unique. A user with several customers keeps the oldest one: it
> takes a newer one's company when it has none, the newer ones' rentals move to it, and the newer ones are deleted.
> Findeks' `InitialCreate` then copies each user's `FindeksRating` to the score of the
> user's customer, and Identity's `RemoveUserFindeksRating` drops the column. A user without a customer loses the
> rating. Startup migrates schemas in alphabetical order, which keeps Findeks ahead of Identity; when migrating by hand,
> do the same, or the ratings are gone before they are copied.

> Upgrading a database from before rentals had a status: `AddRentalStatus` marks every stored rental `Confirmed`, as
> they were booked before booking took the payment. `AddMessaging` adds the outbox and inbox tables to every schema,
> and Payments' `InitialCreate` creates the `payments` schema.

> Upgrading a database from before booking conflicts were enforced: Rentals' `PreventOverlappingRentals` migration
> installs PostgreSQL's `btree_gist` extension and adds exclusion constraints for car and customer periods. The database
> user must be allowed to install that extension, or a database administrator must install it first. Existing
> non-cancelled overlaps (including touching endpoints) must be resolved before migrating; the migration fails rather
> than deleting or cancelling historical bookings automatically.

> Upgrading a database from before rentals kept snapshots: Rentals' `AddRentalSnapshots` migration fills in each stored
> rental's car, customer, company and daily price from what the Fleet, Customers, Identity and Companies schemas hold
> when it runs, so those rentals show the values of that moment rather than of their booking, and computes the total
> price from them. A rental whose car or customer's user is already gone gets empty names and a price of `0`. Startup
> migrates schemas in alphabetical order, which keeps Rentals after the others; when migrating by hand, do the same.

> Upgrading a database from before image dates were instants: Fleet's `StoreCarImageDatesInUtc` migration turns each
> stored image date, written in the API host's local time, into UTC. It reads them in the time zone of the process
> that applies it, so apply it on a machine set to the host's time zone (startup migration does, on the host itself).

**Tests**

- `src/Tests/Rentar.Api.IntegrationTests` drives the API in memory (`WebApplicationFactory`) against throwaway
  PostgreSQL and Redis containers started by Testcontainers, so Docker has to be running. Every module's schema is
  migrated once; each test then truncates all module tables and clears the query cache, in memory and in Redis. Payments
  go through `TestPaymentGateway`, which takes every payment unless a test makes it decline, in place of the simulated
  gateway's coin toss. The background delivery is off: a test calls `DeliverEventsAsync()` to let the modules react, so
  it knows when they have. Rate limiting is off on the shared host, since every test client comes from one address;
  `RateLimitingTests` builds hosts of their own with a small limit. Maintenance is disabled by default, so the schedule
  cannot interfere with other scenarios. A test that needs it opens the window at runtime on the shared host
  (`EnableMaintenance()`, through the factory's `TestSettings`, which every test resets). Only
  `AnEmptyWindow_IsRejectedAtStartup` builds a host of its own, because startup validation runs only while a host
  starts. `AHostWithoutAConnectionString_RefusesToStart` builds its own hosts for the same reason.
  Development seeding is also disabled by default. Its tests turn it on the same way (`EnableSeeding()`) and seed the
  shared host directly to check idempotency, rollback, concurrent runs and the opt-out. Only
  `DevelopmentStartup_SeedsRelatedDemoData_AndUsableAccounts` and `Seeding_IsDisabledOutsideDevelopment` build hosts
  of their own, because they test startup and the host environment.
- `src/Tests/Rentar.ArchitectureTests` enforces the module boundaries and schema ownership described below. No Docker needed.
- `src/Tests/Rentar.Domain.UnitTests` checks each entity's invariants on the domain alone: what its constructor and
  copy methods (`Confirmed()`, `Renamed()`, `NewImage()`, …) refuse, with which `DomainMessages` message, and what
  they keep. It references only the domain projects, so it needs neither the host nor Docker.

```bash
dotnet test --project src/Tests/Rentar.Domain.UnitTests
dotnet test --project src/Tests/Rentar.ArchitectureTests
dotnet test --project src/Tests/Rentar.Api.IntegrationTests
```

`global.json` opts the repository into the Microsoft.Testing.Platform runner that .NET 10 requires.
Package versions are managed centrally in `Directory.Packages.props`.

Code style lives in `.editorconfig`: file-scoped namespaces, no unused usings, and primary constructors. Running
`dotnet format RentarBackend.slnx` applies all of them; for example, it turns a constructor that only stores its
parameters into a primary constructor.

<br>

**API versions**

The version is part of the URL (`/api/v1/...`, `/api/v2/...`). In Development, Scalar at `/docs` has both
versions in a dropdown, and their OpenAPI documents are at `/openapi/v1.json` and `/openapi/v2.json`.
Bruno requests for both versions are in `api-docs/`.

- **v1** keeps its original response envelopes. Maintenance now answers `503` instead of `400` and covers every API
  endpoint. It also refuses input its validators reject (e.g. an update with an empty brand name), with the same error
  body as before, and refuses what the stored data forbids with
  `400 { success: false, message }`: a car whose brand or color is not stored, an image of a car that is not
  stored, a customer of a user that is not stored or not active, a rental of a car or customer that is not stored,
  deleting a brand or color that cars still have, an email another user already has, a second customer for a user,
  signing in as an inactive user, and overlapping bookings of a car or customer. Booking a rental now also takes its
  payment, right after `rentals/add` answers;
  a declined payment cancels the rental, and rental lists leave cancelled rentals out, since v1 knows no statuses.
  Users no longer carry `findeksRating` (ratings are customer scores in v2 now) and `users/getuserfindeksrating` is
  gone; a `findeksRating` sent in a body is ignored. Customers carry `companyId` instead of `companyName` (`null` for
  a customer with no partner company), and rental details take `companyName` from the customer's company. Token expirations and image dates are UTC
  instants with their offset (`...+00:00`), where they were the host's local time without one. It uses action-style routes (`/brands/getall`,
  `/brands/add`, `POST /brands/delete`), answers 200 or 400, and wraps every body in `{ success, message, data }`.
- **v2** is RESTful:
  - Routes name resources, and the HTTP method says what to do with them.
  - Ids are in the path and filters are in the query string.
  - Bodies are the resources themselves, with no envelope; a list is one page of them (see below).
  - Each resource is written by a response record of its own, never by a domain entity, so the domain model can change
    without changing a body (`Rentar.ArchitectureTests` checks it).
  - Errors are [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) problem details (`application/problem+json`);
    validation errors are listed under `errors`.
  - `POST` answers `201 Created` with a `Location` header. `PUT` and `DELETE` answer `204 No Content`.
  - An unknown id answers `404`. During the configured maintenance window, every API endpoint answers `503`.
  - Users never include the password hash or salt.

| v2 route | v1 equivalent |
|----------|---------------|
| `POST /auth/tokens` (log in, `401` on bad credentials) | `POST /auth/login`, `POST /auth/checkpassword` |
| `GET/POST /users`, `GET/PUT /users/{id}`<br>filter: `?email=` | `users/getall`, `getbymail`, `getuserbyid`, `add`, `update`;<br>`POST /users` (`409` if the email is taken) also replaces `auth/register` |
| `GET/POST /brands`, `GET/PUT/DELETE /brands/{id}` | `brands/*` |
| `GET/POST /colors`, `GET/PUT/DELETE /colors/{id}` | `colors/*` |
| `GET/POST /cars`, `GET/PUT/DELETE /cars/{id}`<br>filters: `?brandId=`, `?colorId=` | `cars/getall`, `getcardetails`, `getcardetailsbyid`, `getcarsby*`, `add`, `addreturnabledata`, `update`, `delete` |
| `GET/POST/DELETE /cars/{carId}/images`, `GET/PUT/DELETE /cars/{carId}/images/{imageId}`, `GET /car-images` | `carimages/*` (form field `file`) |
| `GET/POST /customers`, `GET /customers/{id}`<br>filter: `?userId=` | `customers/*` |
| `GET/POST /rentals`, `GET /rentals/{id}`, `GET /rentals/details`, `GET /rentals/availability?carId=&rentDate=&returnDate=`<br>filter: `?carId=` | `rentals/*`, `isrentable` |
| `POST /users/{id}/deactivation` (`204`; `409` for the last full-access employee of a company) | - |
| `GET/POST /companies`, `GET/PUT /companies/{companyId}`, `GET /companies/{companyId}/roles` | - |
| `GET/POST /companies/{companyId}/employees`, `DELETE /companies/{companyId}/employees/{employeeId}` | - |
| `GET /companies/{companyId}/rentals` | - |
| `POST /payments` (`204`, or `402` when declined) | `GET /payments/pay` |
| `GET /findeks/rating` | `GET /findeks/calculate` |
| `GET/POST /customers/{customerId}/score` (`POST` calculates and stores a new Findeks rating) | - |

Registering in v2 takes two calls: `POST /users`, then `POST /auth/tokens`. An inactive user's right credentials answer
`403`. `PUT /users/{id}` leaves whether the user is active as it is; deactivating a user is its own call.

Booking checks both the car's and the customer's schedule. A pending or confirmed rental blocks another booking of
that car or customer for any overlapping period, including periods that share only a start/end instant. Since each
user has only one customer account, this also prevents a user from renting different cars at the same time.
The v2 creation endpoint answers `409 Conflict` for either clash; v1 answers `400` in its usual envelope. Availability
queries are advisory: creation checks again, and database exclusion constraints prevent concurrent requests from
double-booking. A rejected booking creates neither a rental nor a rental-created event, so it cannot take a payment.
Non-overlapping periods and simultaneous bookings of different cars by different customers remain allowed.

A successful booking takes its payment right after: `POST /rentals` answers `201` with the rental's `status` `Pending`,
which turns `Confirmed`, or `Cancelled` when the payment is declined; `GET /rentals/{id}` shows which. A pending rental
holds both its car and its customer. A cancelled one is kept, but holds neither: availability and rental details leave
it out.

The `/companies` routes are the only ones that need an access token (`Authorization: Bearer <token>` from
`POST /auth/tokens`); without one they answer `401`. They act for the caller the token was issued to: a company the
caller does not work at answers `404`, as if it did not exist, and a missing permission answers `403`.

A user has at most one customer account; a second one answers `409`. Its `companyId` is optional: it makes the
customer one of that company's, which needs the user to be its employee; leaving it out stands for a customer with no
partner company (the "other" choice). There is no free-text company name.

**Paging (v2)**

Every v2 `GET` that answers a list answers one page of it, with cursor (keyset) paging:

```json
{
  "items": [
    { "id": 123, "brandName": "BMW" },
    { "id": 124, "brandName": "Audi" }
  ],
  "page": {
    "hasMore": true,
    "nextCursor": "eyJpZCI6MTI0fQ"
  }
}
```

- `?limit=` sets how many items a page holds, 1 to 100; leaving it out answers 25.
- The next page is `?cursor=` set to the `nextCursor` of the page before, with the same filters and limit, e.g.
  `GET /api/v2/cars?brandId=3&limit=10&cursor=eyJpZCI6MTI0fQ`. Leaving the cursor out answers the first page.
- On the last page `hasMore` is `false` and `nextCursor` is `null`.
- Items are ordered by id, and a page holds the items after the cursor's id, so following the cursors lists every
  item once even while items are added or deleted. A page deep into a list costs what the first one does: nothing is
  counted or skipped, which is also why there is no total.
- A cursor is opaque: pass it back as it was given. (It is the last item's key as base64url JSON, `{"id":124}`.)
  A `limit` out of range, or a cursor the API did not write, answers `400` with a validation problem naming `limit`
  or `cursor`.

v1 lists are not paged and still answer every item in their usual envelope, now in id order.

<br>

**Maintenance**

Maintenance is an HTTP concern handled once by shared middleware, not by individual use cases. The schedule in
`src/Bootstrapper/Rentar.Api/appsettings.json` is off by default:

```json
"Maintenance": {
  "Enabled": false,
  "StartTime": "22:00:00",
  "EndTime": "23:00:00"
}
```

Times use the server's local timezone. The start is inclusive and the end is exclusive; overnight windows such as
`23:00:00`–`01:00:00` are supported. Equal start and end times are rejected at startup. Set `Maintenance:Enabled` to
`true` (or the environment variable `Maintenance__Enabled=true`) to enable the schedule. Reloadable configuration
changes apply to subsequent requests; environment variable changes require restarting the process.

During the window, all versioned API endpoints reject reads and writes with `503 Service Unavailable`, a `Retry-After`
header giving the seconds until the window ends, and `Cache-Control: no-store`. v1 keeps its
`{ data: null, success: false, message }` envelope; v2 uses problem details. The gate runs before authentication and
request binding. Static files, documentation, unknown routes and background event delivery remain unaffected; it does
not pause the whole process or cancel requests already in progress.

<br>

**Architecture: modular monolith**

One deployable host, split into modules that each own their data and talk to each other only through contracts.

```
src/
  Bootstrapper/Rentar.Api           host: composes the modules, nothing else
  Shared/
    Rentar.Shared.Kernel            exceptions, entity and integration event markers (no dependencies)
    Rentar.Shared.Application       use case kinds (ICommand, IQuery), handler interfaces and ISender, event publisher and
                                    handler interfaces, validation, the unit of work, the pipeline behaviors (Behaviors/),
                                    ICachedQuery and IInvalidatesCache
    Rentar.Shared.Infrastructure    EF repository base, per-module DbContext and unit of work, use case registration and the
                                    sender, IModule,
                                    messaging (outbox publisher and processor, in-memory event bus, inbox dispatcher)
    Rentar.Shared.Presentation      endpoint discovery, versioned route groups, maintenance gate, exception handler, v1 envelope
  Modules/<Module>/
    Rentar.Modules.<Module>.Contracts       public API other modules may call, and the events it publishes (Events/)
    Rentar.Modules.<Module>.Domain          entities, init-only: a change builds a new one
    Rentar.Modules.<Module>.Application     use cases, contract implementation, EventHandlers/ (reactions to other
                                              modules' events), and under Common/:
                                              Interfaces/ (repositories, ports) and Models/ (query responses)
    Rentar.Modules.<Module>.Presentation    minimal-API endpoints
    Rentar.Modules.<Module>.Infrastructure  DbContext, migrations, repositories, adapters, module registration
  Tests/
```

| Module    | Owns                                   | Schema      | Uses contracts of            |
|-----------|----------------------------------------|-------------|------------------------------|
| Identity  | users, operation claims, auth (JWT)    | `identity`  | Companies                    |
| Fleet     | brands, colors, cars, car images       | `fleet`     | Rentals                      |
| Companies | companies, employees, roles (company IAM) | `companies` | Identity                  |
| Customers | customer accounts                      | `customers` | Identity, Companies          |
| Rentals   | rentals                                | `rentals`   | Customers, Identity, Fleet, Companies, Payments |
| Payments  | payments (no data of its own)          | `payments`  | Rentals                      |
| Findeks   | Findeks ratings, customer scores       | `findeks`   | Customers                    |

Every module has its own `DbContext`, its own schema and its own `__EFMigrationsHistory` table inside that
schema, so modules migrate independently; the schema also holds the module's `OutboxMessages` and `InboxMessages`. Data in another module is referenced by id only: there are no cross-schema
foreign keys or joins. For example, a rental is booked by asking the Fleet, Customers, Identity and Companies
contracts for its car and customer (`GetRentalSnapshotQuery`), and keeps what they answered as its own snapshot:
`Car_*` and `Customer_*` columns, its `DailyPrice` and a `TotalPrice` billing each started 24 hours as a day. Rental
details read only that snapshot, so renaming a color, moving a car to another brand, changing its price or renaming a
user or company never rewrites a past rental.

Inside a module, relationships are mapped as EF Core navigations backed by foreign keys:

| Relationship | Kind | Foreign key | On delete |
|---|---|---|---|
| `Brand.Cars` / `Car.Brand` | one-to-many | `Cars.BrandId` | restrict: a brand goes once no car has it |
| `Color.Cars` / `Car.Color` | one-to-many | `Cars.ColorId` | restrict |
| `Car.Images` / `CarImage.Car` | one-to-many | `CarImages.CarId` | cascade: the rows go with the car, `DeleteCarCommand` deletes the files |
| `User.OperationClaims` / `OperationClaim.Users` | many-to-many through `UserOperationClaim` | `UserOperationClaims.(UserId, OperationClaimId)`, also its key | cascade |
| `Company.Employees` / `Employee.Company` | one-to-many | `Employees.CompanyId` | cascade |
| `Company.Roles` / `Role.Company` | one-to-many | `Roles.CompanyId` | cascade |
| `Employee.Roles` / `Role.Employees` | many-to-many through `EmployeeRole` | `EmployeeRoles.(EmployeeId, RoleId)`, also its key | cascade |

There is no one-to-one relationship: nothing in the model has exactly one of something else. References across
modules (`Customer.UserId`, `Customer.CompanyId`, `Employee.UserId`, `CustomerScore.CustomerId`, `Rental.CarId`,
`Rental.CustomerId`) are plain ids,
indexed where they are looked up. With no foreign key to guard them, creating a customer asks Identity whether its user
exists and is active and, for a company customer, Companies whether the user works there; registering a company or
adding an employee asks Identity about the user; creating a rental asks Fleet and Customers whether its car and customer
exist. Otherwise the request answers `400`. Deleting a car asks Rentals whether any rental is of it, and answers `409`
while one is, so no rental is left pointing at a car that is gone. Calculating a score asks Customers whether the customer exists, and answers
`404` when it does not, since the customer is in the path.

- Each module's `Persistence/Configurations` holds an `IEntityTypeConfiguration<T>` per entity that needs more than the
  conventions, and its context applies them with `ApplyConfigurationsFromAssembly`. Every project compiles with
  nullable reference types on (`Directory.Build.props`, along with implicit usings), so a `string` property is a
  required column and only a `string?` may be `NULL`. Navigations EF Core loads are initialized with `null!`, and the
  private constructor EF Core reads entities through suppresses CS8618, since EF Core sets the stored values after it.
- Queries follow navigations instead of writing joins, e.g. `car.Brand.BrandName` in `CarRepository`, and
  `u.OperationClaims` reads through the join table. Contexts live for one operation, so queries run without tracking.
- A handler checks what it needs from stored data before writing, so a request the keys would refuse gets an answer
  instead of a database error. Two requests can still race past a uniqueness check (two registrations of one email,
  two customer accounts or employments of one user); the unique index then refuses the later write, and its
  repository answers it with the same conflict the check would have (`ConflictMessageFor`), not a 500.
- Navigations are never written to JSON (`AddApiJson`): entities keep the shape v1 clients know, and a response that
  needs related data uses a `<Name>Response` model.
- `ModuleSchemasTests` checks the database holds exactly these foreign keys.

**Integration events: outbox, event bus, inbox**

A module that must hear about a change in another reacts to an integration event instead of being called by it, so the
module that changed does not depend on the ones that react. Asking a question (does this car exist?) stays a call to
the other module's API; telling others that something happened is an event.

| Event (publisher) | Published by | Reactions |
|---|---|---|
| `EmployeeRemovedEvent` (Companies) | `RemoveEmployeeCommand`, `RemoveUserFromCompaniesCommand` | Customers: a customer who rented for that company becomes one with no company (`ClearCustomerCompanyCommand`) |
| `UserDeactivatedEvent` (Identity) | `DeactivateUserCommand` | Companies: removes the user from every company (`RemoveUserFromCompaniesCommand`, which publishes `EmployeeRemovedEvent`). Rentals: cancels the user's rentals that have not started (`CancelUpcomingRentalsOfUserCommand`) |
| `CustomerCreatedEvent` (Customers) | `CreateCustomerCommand` | Findeks: calculates the customer's score (`CalculateCustomerScoreCommand`) |
| `RentalCreatedEvent` (Rentals) | `CreateRentalCommand` | Payments: takes the payment (`TakeRentalPaymentCommand`) |
| `PaymentSucceededEvent` / `PaymentDeclinedEvent` (Payments) | `TakeRentalPaymentCommand` | Rentals: confirms the pending rental, or cancels it (`ConfirmRentalCommand`, `CancelRentalCommand`) |

```
use case ──(its transaction)──> own tables + own OutboxMessages
                                        │  after commit
OutboxProcessor ── IEventBus (in-memory) ── IntegrationEventDispatcher
                                        │  per subscriber, in its own transaction
                     subscriber's use case + subscriber's InboxMessages
```

- An event is a sealed record in the publisher's `Contracts/Events`, named in the past tense with an `Event` suffix
  (`CustomerCreatedEvent`), carrying ids and facts. A reaction is a sealed `<Event>Handler`
  (`CustomerCreatedEventHandler`) in the subscriber's `Application/EventHandlers`: like an endpoint, it turns
  the event into one of its own use cases and runs it.
- **Outbox.** A use case publishes through `IEventPublisher`, which adds the event to the `OutboxMessages` table in the
  publishing module's own schema, inside the use case's transaction (every command runs in its module's; the
  publisher refuses outside one). So an event exists exactly when its change does: a rolled back use case publishes nothing, and a
  committed one never loses its event. Every module has an outbox and an inbox, so even Payments, which stores no
  data, has a `payments` schema now.
- **Event bus.** `OutboxProcessor` hands every due message to the `IEventBus` and marks it processed once the bus
  took it. `OutboxBackgroundService` runs it as soon as a transaction that published an event commits, and every
  `Messaging:Outbox:PollingInterval` for retries. `InMemoryEventBus` delivers within the process; a broker (RabbitMQ,
  Azure Service Bus) can replace it, with its consumers handing messages to `IntegrationEventDispatcher`.
- **Inbox.** Delivery is at least once, so `IntegrationEventDispatcher` runs each subscriber in a scope and a transaction
  of its own (its module's unit of work, which the subscriber's use case joins) together with an `InboxMessages` row in
  the subscriber's schema, keyed by message id and handler. A message delivered
  again is skipped by the handlers that already handled it, and two processes delivering the same message can not both
  apply it.
- **Failures.** A failing reaction rolls back only itself; the other subscribers still handle the event. The message
  stays in the outbox and is delivered again after 2, 4, 8, ... seconds (up to `MaxRetryDelay`); after `MaxAttempts`
  it is left in the outbox with its `Error`, for someone to look at (set `Attempts` back to 0 to retry it).
  Messages of one module go out in the order they were published, but a failed one does not hold back the next.
- **Consequence: reactions are eventual.** They run right after the use case, not inside it, so a response shows the
  publisher's change only: `POST /rentals` answers the rental `Pending`, and its payment confirms or cancels it a
  moment later. A rule the reacting module must hold is still asked of it first, synchronously: deactivating the last
  full-access employee of a company asks Companies and answers `409`, rather than failing later in Companies' reaction.
- Outbox settings live under `Messaging:Outbox` in `appsettings.json` (`DeliverInBackground`, `PollingInterval`,
  `BatchSize`, `MaxAttempts`, `MaxRetryDelay`).

Boundary rules (checked by `Rentar.ArchitectureTests` on the compiled assemblies):

- Domain uses only the Kernel. Contracts use nothing but the Kernel.
- Application uses its own Domain and Contracts, `Shared.Application`, and the **Contracts** of other modules - nothing else of theirs.
- Presentation uses its own Application/Domain, `Shared.Application` (to call use cases) and `Shared.Presentation`, never Infrastructure.
- Infrastructure is the module's composition root (`IModule`); it is the only module project the host references.
- Shared projects never reference a module.

Adding a module: create the five projects, implement `IModule` in its Infrastructure (in `AddServices`, register its
context with `AddModuleDbContext<TContext>("<schema>", <Application assembly>)`, its repositories and module API, and
its use cases with `AddUseCases(<Application assembly>)`), and add it to the `modules` array in `Program.cs`.

**Use cases**

Each operation of a module is one use case in its Application project. A use case is one file that holds a record
describing it, its validator if it has one, and a sealed handler, e.g. `Brands/Commands/CreateBrandCommand.cs`:

```csharp
public sealed record CreateBrandCommand(string BrandName) : ICommand<Brand>;

public sealed class CreateBrandCommandValidator : UseCaseValidator<CreateBrandCommand>
{
    public CreateBrandCommandValidator() => RuleFor(b => b.BrandName).ValidBrandName();
}

public sealed class CreateBrandCommandHandler(IBrandRepository brandRepository) : ICommandHandler<CreateBrandCommand, Brand>
{
    public async Task<Brand> HandleAsync(CreateBrandCommand command, CancellationToken cancellationToken = default) { ... }
}
```

- The record states its kind and what it answers with. A command changes state: it is an `ICommand`, handled by an
  `ICommandHandler<TCommand>`, or an `ICommand<TResult>`, handled by an `ICommandHandler<TCommand, TResult>`, when the
  caller needs something back (e.g. the created record). A query only reads: it is an `IQuery<TResult>`, handled by an
  `IQueryHandler<TQuery, TResult>`. The handler interfaces are constrained to the kinds, so a handler and its record
  that disagree do not compile.
- Everything that waits on I/O is asynchronous, from the endpoint down: `HandleAsync`, repositories, module APIs, image
  storage and validation return a `Task` and take the request's `CancellationToken`, which every endpoint passes on.
  Work that never waits (hashing, issuing a token, the Findeks rating) stays synchronous inside
  them, and so does deleting an image file, which has no asynchronous API. A handler that only forwards a call
  returns its task; one with any logic of its own is `async`, so even a refusal arrives through the task.
- Naming follows the kind: `<UseCase>Command` in a `Commands` folder (`CreateCustomerCommand`), `<UseCase>Query` in a
  `Queries` folder (`GetCustomersQuery`), with `<UseCase>Command|QueryHandler` and `...Validator` next to the record.
  The folders sit inside the entity folder where a module has one (`Fleet.Application/Cars/Queries`), and the
  namespace follows the folder.
- What use cases share sits under the Application project's `Common` folder: the interfaces Infrastructure implements
  (`Common/Interfaces/ICarRepository.cs`, `IImageStorage`, `ITokenHelper`) and the read models queries answer with,
  named `<Name>Response` (`Common/Models/CarDetailResponse.cs`). There are no DTOs.
- Endpoints, module APIs, event handlers and seeders run a use case by sending its record through `ISender`, e.g.
  `await sender.SendAsync(new CreateBrandCommand(name), cancellationToken)`, which answers with the result the record
  declares (`Brand`); a command without a result answers with a plain `Task`. The sender is in-house, not MediatR. It
  finds the record's handler in the caller's scope and runs it in the pipeline below. Nothing takes a handler itself,
  which would run without the pipeline.
- Handlers rarely run other use cases: they use repositories, read other modules through their module APIs, and
  endpoints combine use cases where needed (v1 login = `VerifyCredentialsQuery` + `CreateAccessTokenCommand`). A handler
  that needs another use case of its own module sends it through `ISender`, so it runs with its behaviors like any
  other: `CreateRentalCommandHandler` sends `GetRentalSnapshotQuery` for the car, customer and daily price the rental
  keeps.
- A query that lists is an `IPagedQuery<T>`, which makes it an `IQuery<Page<T>>`: it takes an optional
  `PageRequest? Page` (the key to continue after, and a size) and answers a `Page<T>`
  (`GetBrandsQuery(PageRequest? Page = null) : IPagedQuery<Brand>` answers `Page<Brand>`). v2
  endpoints bind it with `[AsParameters] PageParameters`, which turns `?cursor=` into the key, and answer
  `RestResults.Paged(page)`, which writes the next key as a cursor; v1 and other use cases leave it `null` and get
  every item as one page. Repositories page in the database by key (`GetPageAsync`, or `ToPageAsync` with a
  `PageKey<T>`), and one shared `PagedQueryValidator` checks the size of every such query, so a list query needs no
  validator of its own for it.
- `AddUseCasePipeline` (called once in `Program.cs`, after every module is added) registers the sender and the
  behaviors in `Rentar.Shared.Application/Behaviors`. Each is one `IUseCaseBehavior<TUseCase, TResult>`, written once
  for commands and queries alike, that runs the rest of the pipeline with `next`. The list reads outermost first, and
  each behavior is added for commands, for queries or for both:

  ```csharp
  pipeline
      .Add(typeof(ValidationBehavior<,>))
      .AddForQueries(typeof(QueryCachingBehavior<,>))      // a query that implements ICachedQuery
      .AddForCommands(typeof(CacheInvalidationBehavior<,>)) // a command that implements IInvalidatesCache
      .AddForCommands(typeof(TransactionBehavior<,>));     // every command
  ```

  Invalid input never reaches the cache or a transaction, and a cache is cleared only once the change it tells about has
  committed. Each behavior is a keyed open generic, keyed by `UseCaseKind`; the container hands the sender a kind's
  behaviors in the order they were added and leaves out one whose constraint the record does not satisfy, so a query
  without a cache marker is only validated, and a command without one is validated and run in its transaction.
  `UseCasePipelineTests` pins the order.
- `Rentar.ArchitectureTests` checks that no managers or services are left, that every handler is sealed and named after
  its record, that every use case is a sealed record of exactly one kind, named and filed after it, with exactly one
  handler, that every paged query is an `IPagedQuery<T>`, that every handler is registered, and the same for validators.
  It checks that no code takes a handler as a parameter, and resolves every use case's handler and behaviors, which
  building the container does not check for open generic behaviors. It also checks that Application interfaces live in
  `Common.Interfaces`, that no type is named `*Dto`, that entity properties are `init`-only, and that every repository
  and module API method returns a `Task` and takes a `CancellationToken`. For events it checks that each is a sealed
  record named `*Event` in its module's `Contracts.Events` with at least one subscriber, that each event handler is
  sealed, named after its one event (`<Event>Handler`), filed in `EventHandlers` and registered, that whatever publishes
  is a command handler, and that every module's context maps an outbox and an inbox and registers them for its own
  Contracts and Application. Since a command finds its module's unit of work by the assembly that declares it, every use
  case record lives in its handler's assembly, and no assembly uses `System.Transactions`. `IInvalidatesCache` may only
  be implemented by a command record and `ICachedQuery` only by a query record, since the behaviors wrap nothing else.
  The module registrations must build with no singleton holding a scoped service, and `PagedQueryValidator` must check
  every paged query and no other.

<br>

**Companies and their IAM**

A company is registered by a signed-in user, who becomes its first employee. Employees are Identity users; a user can
work at several companies, and can also be a customer of one of them (`Customer.CompanyId`).

- **Permissions** are a fixed catalogue in `CompanyPermissions` (Companies contracts, since other modules check them):
  `company.manage`, `employees.read`, `employees.manage`, `rentals.read`.
- **Roles** belong to one company and grant a set of permissions; an employee holds one or more of them. Every company
  starts with copies of the predefined roles: **Owner** (every permission), **Admin** (`employees.*`, `rentals.read`)
  and **Member** (none). `Role.IsPredefined` tells them from roles a company creates, which is not exposed yet.
- An employee grants or removes only what they hold themselves: adding someone with a role whose permissions the caller
  lacks, or removing someone who holds such permissions, answers `403`. So an Admin can not make an Owner or remove one.
- A company always keeps an employee who holds every permission; removing the last one answers `400`, and
  deactivating their user answers `409`.
- Removing an employee, or deactivating their user, also ends their customer account's company when it is that
  company, once `EmployeeRemovedEvent` is delivered.
- Use cases take the acting user as part of the record (`ActorUserId`), read from the access token by the endpoint, so
  a handler never trusts a body for who is asking.
- Adding a permission later: add it to `CompanyPermissions.All`, and grant it to the stored Owner roles in a migration,
  since roles are copied when a company registers.

<br>

**Validation**

Each rule has one home, chosen by what it needs:

| Rule | Lives in | Fails with |
| --- | --- | --- |
| About the input alone: required, length, format, how fields relate (return date after rent date) | The use case's validator, a `UseCaseValidator<TUseCase>` next to its record | `ValidationException`: 400 with every failure, grouped by field |
| Needs stored data: unique email, record exists (a car's brand and color, an image's car), a brand or color no car has before it is deleted, at most 5 images per car | The handler, backed by the database's keys and unique indexes | A Kernel exception (`ConflictException`, `NotFoundException`, `BusinessRuleException`, ...) |
| Must hold for an entity however it is changed | The domain, once entities have behavior. Today they are plain data, so none live there yet | |

- Validators run on their own. `AddUseCases` registers them, and a behavior (`AddUseCasePipeline`, called once in
  `Program.cs`) runs a use case's validators before its handler, ahead of every other behavior. A use case
  with no validator passes. Handlers have no attribute to forget.
- Each property stops at its first failing rule, so an empty name is reported as missing, not also as too short.
- When several use cases take the same field, its rules live once in `<Entity>Rules` as `IRuleBuilder` extensions,
  e.g. `ValidBrandName()` for `CreateBrandCommand` and `UpdateBrandCommand`.
- The one exception is `UpdateColorCommand`, which checks its name in the handler: v1 has always answered it with
  `"Color Name is Invalid"`, and `V1ContractTests` pins that.

<br>

**Cross-cutting**

- Errors: use cases return plain values and throw the Kernel exceptions (`BusinessRuleException`, `NotFoundException`,
  `ConflictException`, `ForbiddenException`, `InvalidCredentialsException`, `UnavailableException`) when they refuse a request.
  `ApiExceptionHandler`, an ASP.NET Core `IExceptionHandler`, turns them into problem details for v2 and into the
  `{ success, message, data }` body for v1. `V1ContractTests` pins every v1 response.
- Transactions: every command runs in its module's transaction, through that module's `IUnitOfWork` over the
  module's context for the scope (one per request), which its repositories and message store share.
  `TransactionBehavior` begins it, saves and commits once the handler succeeds, and rolls it back otherwise; a
  command run inside a transaction already open (the event dispatcher's, or development seeding's) joins it.
  - Repositories save each write at once (write-through), so a generated id is set when the write returns and a later
    read sees it; the transaction makes the command's writes commit or roll back together. After each write the
    context forgets what it tracked, as if the write had run on a context of its own.
  - Work that must wait for the outcome registers a callback on the unit of work: an image file is deleted once the
    change that drops it commits, a file stored for a change that rolls back is deleted again, a cache tag is dropped
    again once an outer transaction commits, and the outbox signals delivery after commit.
  - A command changes only its own module's data. Reading another module through its API runs on that module's own
    connection, outside the transaction, which at read committed sees what a read inside it would.
  - The level is read committed. Under serializable PostgreSQL aborted one of two concurrent requests with SQLSTATE
    40001, which nothing retried, so its client got a 500.
  - A use case whose check a concurrent one could make stale takes a transaction-level advisory lock first
    (`AdvisoryLocks`, one class per kind of thing locked), so the two take turns and the second answers with the use
    case's own refusal: bookings lock their car and customer, an image upload its car (at most five images), and
    removing an employee its company (one employee keeps every permission).
- Caching, which a use case's record opts into by implementing a marker, applied by the behaviors above:
  - `ICachedQuery` (`static CacheTag`, `static CacheDuration`) answers a query from FusionCache, keyed by the query's
    type and its JSON, e.g. `...Cars.Queries.GetCarsByBrandQuery:{"BrandId":1,"Page":null}`; the cancellation token is
    not part of the key. Concurrent misses for one query on one host run the handler once. Each caller gets its own
    copy of the answer.
  - An empty answer (`null`, or a page without items) is what any id a client makes up is answered with. It is cached
    for 30 seconds only (or the query's `CacheDuration`, if shorter), which spares the database a client asking for
    the same one again and again, and it is the first entry the memory drops when full. An empty page asked for with
    a cursor is not cached at all: a client only gets a cursor while items follow, so it was made up, or its items
    have just gone. A command drops empty answers with the rest of its tags.
  - Each host keeps answers in memory (L1), at most `Caching:MemoryEntryLimit` of them (1,000), since a client can still
    ask for many distinct non-empty pages (every `limit` and `cursor`). Once full, a new answer is not kept in memory
    until the least recently used ones are dropped.
  - With `ConnectionStrings:Redis` set, the hosts also share answers through Redis (L2), under keys prefixed `rentar:`,
    so a host that has not answered a query yet reads another host's answer instead of the database. A Redis backplane
    tells every host to drop what it keeps in memory for an entry another host changed, which is how a command on one
    host reaches the answers cached on the others. Entries expire with their query's `CacheDuration`, but Redis itself
    is not capped here: give it a `maxmemory` in production, and mind that a policy evicting FusionCache's tag keys
    (`rentar:__fc:t:*`) would let answers a command dropped come back.
  - A Redis that fails or hangs slows a host only briefly. The client waits `Caching:RedisTimeout` (1 s) to connect and
    for each read or write, replacing any timeouts in the connection string; a read that takes longer is a miss, so
    the query runs against the database. After an error, the host leaves Redis and the backplane alone for
    `Caching:RedisCircuitBreakerDuration` (5 s), and sends the writes and notifications it skipped once Redis answers
    again. A host whose Redis took connections but never answered served its first request in about 4 s and the next
    in milliseconds; with the client's defaults every request waited 12 to 27 s.
  - `IInvalidatesCache` (`static CacheTags`) drops every answer cached under its tags, on every host, once the command
    has succeeded.
    Fleet's car lists use `CarQueryCache.Tag`, which every change to a car, its brand or color name, or its images
    invalidates.
- No response carries a password hash or salt, in v2 or v1: v1's user bodies (`users/getall`, `getbymail`,
  `getuserbyid`, `update`, `auth/checkpassword`) are a `UserResponse` with the fields v1 always sent, less those two.
- Security: PBKDF2 password hashing (ASP.NET Core Identity's `PasswordHasher`, HMAC-SHA512, 210,000 iterations,
  constant-time comparison), JWT access tokens (Identity module). Hashes stored before (one HMAC-SHA512 keyed by a
  salt) still sign their user in once; that sign-in replaces them with a PBKDF2 hash, as it does a PBKDF2 hash of
  fewer iterations. The test host hashes with 1,000 iterations to keep the suite fast.
- Uploaded car images are stored under `src/Bootstrapper/Rentar.Api/wwwroot/uploads` (`Paths:DefaultCarImagePath`)

**Dependency Resolver**: _Microsoft.Extensions.DependencyInjection, with Scrutor for scanning_

**Validation**: _FluentValidation_

**Caching**: _FusionCache, in memory and in Redis, with a Redis backplane_

**Database Operations & Data Access Operations**: _EntityFrameworkCore (PostgreSQL / Npgsql)_

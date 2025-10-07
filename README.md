# CarDealer API (.NET 9)

Car dealership management API demonstrating CRUD, role-based access, and security best practices.

## Features

* Users: **Register** & **Login** with roles (**Admin**, **Customer**)
* Vehicles:

  * Public: **Browse with filters & paging**, **View details**
  * Admin: **Add**, **Update**
* Purchases:

  * Customer: **Create purchase request**, **View my purchases**
  * Admin: **Complete sale** (marks vehicle as Sold)
* Security & DX:

  * **JWT Bearer** + **Role-based authorization**
  * **Swagger / OpenAPI** (UI enabled in all environments)
  * **ProblemDetails** error responses
  * **Global IP Rate Limiting** (100 req/min)

---

## Tech Stack

* **.NET 9 Minimal API**
* **EF Core 9** (SQLite)
* **ASP.NET Identity** (roles & users)
* **Swashbuckle** (Swagger)
* **Rate Limiting Middleware**, **ProblemDetails**

---

## Prerequisites

* **.NET SDK 9** installed
* (Optional) EF Core tools:

  ```bash
  dotnet tool install -g dotnet-ef
  ```

---

## Project Layout

```
.
├─ src/
│  └─ CarDealer.Api/
│     ├─ Models/           # Vehicle, Purchase, ApplicationUser, DTOs
│     ├─ Data/             # ApplicationDbContext, DbSeeder
│     ├─ Services/         # JwtTokenService
│     ├─ Program.cs        # Minimal API endpoints & wiring
│     └─ appsettings.json
└─ README.md
```

---

## App Settings

Edit `src/CarDealer.Api/appsettings.json` and ensure it contains:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=car_dealer.db"
  },
  "Jwt": {
    "Issuer": "CarDealer",
    "Audience": "CarDealer",
    "Key": "REPLACE_WITH_A_LONG_RANDOM_SECRET_AT_LEAST_32_CHARS",
    "ExpiresMinutes": 60
  }
}
```

> Replace `Jwt:Key` with a **long, random secret** (≥ 32 characters).

---

## Getting Started

```bash
# Restore and build
dotnet restore
dotnet build

# (Optional) Create DB if migrations are present but DB not created
# Note: The app also calls Migrate on startup via DbSeeder.
dotnet ef database update --project src/CarDealer.Api

# Run
dotnet run --project src/CarDealer.Api
```

Open **Swagger** at the URL printed in the console (e.g., `https://localhost:7042/swagger`).

---

## Seed Data (on first run)

The app seeds data automatically (via `DbSeeder`):

* **Roles:** `Admin`, `Customer`
* **Users:**

  * Admin → `admin@dealer.test` / `Admin123`
  * Customer → `customer@dealer.test` / `Customer123`
* **Vehicles:** ~10 demo vehicles

---

## Authentication in Swagger

1. Use `POST /auth/login` to obtain a token.
2. Click **Authorize** in Swagger.
3. Enter: `Bearer {token}`.
4. Call protected endpoints as Admin/Customer.

---

## API Reference (Summary)

### Auth

* `POST /auth/register` — Register user (default role **Customer**)
* `POST /auth/login` — Returns `{ token, expiresAtUtc, roles }`

### Vehicles

* `GET /vehicles?make=&model=&minYear=&maxYear=&minPrice=&maxPrice=&sort=&page=&pageSize=` (Public)

  * `sort` supports: `priceAsc`, `priceDesc`, `yearAsc`, `yearDesc`
  * `page` default 1; `pageSize` default 10 (max 100)
* `GET /vehicles/{id}` (Public)
* `POST /vehicles` (Admin)
* `PUT /vehicles/{id}` (Admin)

### Purchases

* `POST /purchases` (Customer) — Create **Requested** purchase if vehicle is **Available**
* `GET /purchases/mine` (Customer) — View own purchase history
* `POST /purchases/{id}/complete` (Admin) — Complete sale (marks vehicle **Sold**, purchase **Completed**)

### Customers

* `GET /customers?page=&pageSize=&email=` (Admin) — List customers with optional email search

---

## cURL Examples

> Adjust the base URL/port printed by your app. The examples below assume `https://localhost:7042`.

### Register (Customer)

```bash
curl -k -X POST "https://localhost:7042/auth/register" \
  -H "Content-Type: application/json" \
  -d '{"email":"user1@test.com","password":"Secret123"}'
```

### Login (Admin) — get token

```bash
# With jq (Linux/macOS)
TOKEN=$(curl -ks -X POST "https://localhost:7042/auth/login" \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@dealer.test","password":"Admin123"}' | jq -r .token)
echo "$TOKEN"

# Without jq: copy the "token" value from the JSON response manually
```

### Public: browse vehicles

```bash
curl -k "https://localhost:7042/vehicles?make=Toyota&minYear=2019&page=1&pageSize=5"
```

### Admin: add a vehicle

```bash
curl -k -X POST "https://localhost:7042/vehicles" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"make":"Toyota","model":"Corolla","year":2023,"price":95000,"status":0}'
```

### Login (Customer)

```bash
CTOKEN=$(curl -ks -X POST "https://localhost:7042/auth/login" \
  -H "Content-Type: application/json" \
  -d '{"email":"customer@dealer.test","password":"Customer123"}' | jq -r .token)
echo "$CTOKEN"
```

### Customer: request a purchase (vehicleId=1)

```bash
curl -k -X POST "https://localhost:7042/purchases" \
  -H "Authorization: Bearer $CTOKEN" \
  -H "Content-Type: application/json" \
  -d '{"vehicleId":1}'
```

### Customer: my purchases

```bash
curl -k -H "Authorization: Bearer $CTOKEN" \
  "https://localhost:7042/purchases/mine"
```

### Admin: complete sale (purchase id=1)

```bash
curl -k -X POST "https://localhost:7042/purchases/1/complete" \
  -H "Authorization: Bearer $TOKEN"
```

### Admin: list customers

```bash
curl -k -H "Authorization: Bearer $TOKEN" \
  "https://localhost:7042/customers?page=1&pageSize=10&email=@dealer.test"
```

---

## Security Notes

* **JWT** with **role-based** authorization (Admin/Customer)
* DTO validation on inputs (basic)
* **ProblemDetails** for standardized error responses
* **IP Rate Limiting**: 100 req/min per IP (returns `429 Too Many Requests` on exceed)

---

## Troubleshooting

* **401/403**: Missing/expired token or insufficient role.
  Make sure you **Authorize** with `Bearer {token}` in Swagger or send `Authorization` header in cURL.
* **`dotnet ef` not found**:
  `dotnet tool install -g dotnet-ef`
* **SQLite locked / stale db** (dev only):
  Stop the app, close DB browser, delete `car_dealer.db`, run again (seeding will recreate).

---

## Notes for Reviewers

* Minimal, clean solution designed for quick evaluation:

  * Implements the core use cases & role-based security
  * OpenAPI available in all environments
  * Optional polish: rate limiting & unified errors
* Extensions (if given more time): Serilog, tests, Dockerfile, more filters (mileage/color), concurrency checks

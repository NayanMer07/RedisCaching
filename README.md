# ⚡ ProductCacheApi — Redis Caching in .NET Core 8

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/en-us/download/dotnet/8)
[![Redis](https://img.shields.io/badge/Redis-7.0-DC382D?style=flat-square&logo=redis&logoColor=white)](https://redis.io/)
[![Azure Cache](https://img.shields.io/badge/Azure%20Cache%20for%20Redis-Deployed-0078D4?style=flat-square&logo=microsoft-azure&logoColor=white)](https://azure.microsoft.com/en-us/products/cache)
[![License: MIT](https://img.shields.io/badge/License-MIT-green?style=flat-square)](LICENSE)
[![CI/CD](https://img.shields.io/badge/CI%2FCD-GitHub%20Actions-2088FF?style=flat-square&logo=github-actions&logoColor=white)](/.github/workflows/deploy.yml)

A **production-ready REST API** demonstrating industry-standard Redis caching patterns in .NET 8. Built with `StackExchange.Redis`, this project covers all four essential caching patterns — Cache-Aside, Write-Through, Cache Invalidation, and Distributed Locking — deployed on Azure Cache for Redis.

---

## 📋 Table of Contents

- [Overview](#-overview)
- [Why Redis Caching?](#-why-redis-caching)
- [Project Structure](#-project-structure)
- [API Endpoints](#-api-endpoints)
- [Caching Patterns Implemented](#-caching-patterns-implemented)
- [Prerequisites](#-prerequisites)
- [Getting Started](#-getting-started)
- [Configuration](#-configuration)
- [Running Locally](#-running-locally)
- [Testing Cache Behaviour](#-testing-cache-behaviour)
- [Deployment](#-deployment)
- [How to Use the API](#-how-to-use-the-api)
- [Architecture](#-architecture)
- [Best Practices Applied](#-best-practices-applied)
- [Contributing](#-contributing)

---

## 🌐 Overview

This project is a **Product Management API** with a full Redis caching layer sitting between the API and the data store. Every read is served from Redis when available, every write invalidates stale keys, and the service falls back gracefully to the database when Redis is unavailable.

**Key features:**
- ✅ Generic `ICacheService` / `RedisCacheService` — reusable across any project
- ✅ All 4 caching patterns: Cache-Aside, Write-Through, Invalidation, Distributed Locking
- ✅ Fail-open error handling — Redis outage never breaks the API
- ✅ Structured logging with cache HIT / MISS tracking
- ✅ TTL-based expiry per data type
- ✅ Docker-based local Redis for zero-friction development
- ✅ Azure Cache for Redis in production with SSL
- ✅ CI/CD via GitHub Actions

---

## ⚡ Why Redis Caching?

| Metric | Without Cache | With Redis Cache |
|--------|--------------|-----------------|
| Read latency | ~200ms (DB query) | ~1ms (in-memory) |
| DB load | Every request | Cache misses only |
| Scalability | DB becomes bottleneck | Cache absorbs traffic spikes |
| Cost | High (DB compute) | Lower (fewer DB operations) |

Redis stores data in RAM and returns responses in under 1ms — up to **200× faster** than a typical database query.

---

## 📁 Project Structure

```
ProductCacheApi/
├── .github/
│   └── workflows/
│       └── deploy.yml              # GitHub Actions CI/CD pipeline
├── Controllers/
│   └── ProductsController.cs       # HTTP endpoints — Cache-Aside in action
├── Services/
│   ├── ICacheService.cs            # Cache abstraction interface
│   ├── RedisCacheService.cs        # Redis implementation (StackExchange.Redis)
│   ├── IProductService.cs          # Product data interface
│   └── ProductService.cs           # In-memory product store (swap with EF Core)
├── Models/
│   └── Product.cs                  # Product record type
├── Program.cs                      # DI registration, middleware setup
├── appsettings.json                # Base configuration
├── appsettings.Production.json     # Production config (connection string from env)
├── local.settings.json             # Local secrets — NOT committed to git
├── ProductCacheApi.csproj          # NuGet packages
└── README.md                       # This file
```

---

## 🔌 API Endpoints

Base URL (local): `https://localhost:5001/api`

| Method | Endpoint | Description | Cache Behaviour |
|--------|----------|-------------|----------------|
| `GET` | `/api/products` | Get all products | Cache-Aside on key `products:all` |
| `GET` | `/api/products/{id}` | Get product by ID | Cache-Aside on key `products:{id}` |
| `POST` | `/api/products` | Create a product | Write-Through + invalidate list |
| `DELETE` | `/api/products/{id}` | Delete a product | Invalidate item key + list key |

### Sample Response — GET /api/products

```json
{
  "source": "cache_or_db",
  "data": [
    { "id": 1, "name": "Laptop Pro", "price": 1299.99, "category": "Electronics" },
    { "id": 2, "name": "Wireless Mouse", "price": 49.99, "category": "Accessories" }
  ]
}
```

---

## 🔁 Caching Patterns Implemented

### 1. Cache-Aside (Lazy Loading)
Check cache → on miss, load from DB → store in cache → return. The most common pattern for read-heavy workloads.

**Where:** `RedisCacheService.GetOrSetAsync()` → called from `ProductsController.GetAll()` and `GetById()`

```csharp
var data = await _cache.GetOrSetAsync(
    key:     "products:all",
    factory: () => _products.GetAllAsync(),   // only called on miss
    ttl:     TimeSpan.FromMinutes(30));
```

---

### 2. Write-Through
On every write, update both the DB and cache simultaneously. Cache is always fresh after mutations.

**Where:** `ProductsController.Create()` — after DB write, immediately caches the new item

```csharp
var created = await _products.CreateAsync(product);
await _cache.SetAsync($"products:{created.Id}", created, _ttl);  // write-through
```

---

### 3. Cache Invalidation
After any mutation, remove stale cache keys. The next read auto-repopulates via Cache-Aside.

**Where:** `ProductsController.Create()` and `Delete()` — invalidate both item key and collection key

```csharp
// On Create — list is now outdated
await _cache.RemoveAsync("products:all");

// On Delete — remove item + list
await _cache.RemoveAsync($"products:{id}");
await _cache.RemoveAsync("products:all");
```

---

### 4. Distributed Locking (Cache Stampede Prevention)
When a hot key expires, only ONE request rebuilds it while others wait. Prevents hundreds of simultaneous DB hits.

**Where:** `GetProductsWithLockAsync()` — drop-in replacement for high-traffic endpoints

```csharp
// Atomic: only succeeds if lock key doesn't exist
var lockAcquired = await _db.StringSetAsync(
    lockKey, "1", TimeSpan.FromSeconds(10), When.NotExists);

if (!lockAcquired) {
    await Task.Delay(100);  // wait and retry
    return await GetProductsWithLockAsync();
}
```

> **When to use:** Switch `GetAll()` from `GetOrSetAsync` to `GetProductsWithLockAsync` for any endpoint serving high concurrent traffic on a single key.

---

## 🛠 Prerequisites

| Tool | Version | Download |
|------|---------|----------|
| .NET SDK | 8.0+ | [dot.net/download](https://dotnet.microsoft.com/download) |
| Docker Desktop | Latest | [docker.com](https://www.docker.com/products/docker-desktop) |
| Visual Studio Code | Latest | [code.visualstudio.com](https://code.visualstudio.com) |
| Azure Account | Free | [portal.azure.com](https://portal.azure.com) |

**Recommended VS Code Extensions:**
- `ms-dotnettools.csdevkit` — C# Dev Kit
- `humao.rest-client` — HTTP request testing
- `ms-azuretools.vscode-docker` — Docker integration

**Verify your tools:**
```bash
dotnet --version    # 8.x.x
docker --version    # 24.x or newer
```

---

## 🚀 Getting Started

### 1. Clone the Repository

```bash
git clone https://github.com/your-username/ProductCacheApi.git
cd ProductCacheApi
```

### 2. Install Dependencies

```bash
dotnet restore
```

### 3. Start Redis with Docker

```bash
# Pull and run Redis 7 locally
docker run -d \
  --name redis-local \
  -p 6379:6379 \
  redis:7-alpine

# Verify it's running
docker exec -it redis-local redis-cli ping
# → PONG
```

### 4. Configure Local Settings

Create `local.settings.json` in the project root (already in `.gitignore`):

```json
{
  "IsEncrypted": false,
  "Values": {
    "AzureWebJobsStorage": "UseDevelopmentStorage=true"
  },
  "ConnectionStrings": {
    "Redis": "localhost:6379"
  },
  "CacheSettings": {
    "DefaultTTLMinutes": 10,
    "ProductTTLMinutes": 30
  }
}
```

> ⚠️ **Never commit `local.settings.json`** — it contains connection strings and secrets.

---

## ⚙️ Configuration

| Setting | Where | Value |
|---------|-------|-------|
| `ConnectionStrings:Redis` | `local.settings.json` (local) / Azure App Settings (prod) | `localhost:6379` or Azure Redis connection string |
| `CacheSettings:DefaultTTLMinutes` | `appsettings.json` | `10` |
| `CacheSettings:ProductTTLMinutes` | `appsettings.json` | `30` |

**Azure production connection string format:**
```
yourname.redis.cache.windows.net:6380,password=PRIMARY_KEY,ssl=True,abortConnect=False
```

> Always include `abortConnect=False` so the app starts even if Redis is temporarily unavailable.

---

## 💻 Running Locally

```bash
# Ensure Redis is running first
docker start redis-local

# Start the API
dotnet run

# API available at:
# https://localhost:5001
# Swagger UI: https://localhost:5001/swagger
```

**Debug in VS Code:** Press `F5` — breakpoints work natively in C#.

---

## 🧪 Testing Cache Behaviour

### Observe Cache Miss → Hit with curl

```bash
# 1st call — MISS (loads from DB ~200ms, populates cache)
curl https://localhost:5001/api/products

# 2nd call — HIT (served from Redis ~1ms)
curl https://localhost:5001/api/products

# Create a product (triggers Write-Through + Invalidation)
curl -X POST https://localhost:5001/api/products \
  -H "Content-Type: application/json" \
  -d '{"name":"Monitor 4K","price":449.99,"category":"Electronics"}'

# 3rd call — MISS again (cache was invalidated by Create)
curl https://localhost:5001/api/products
```

**Watch the logs** — you will see `Cache MISS` on the first call and `Cache HIT` on the second.

### Inspect Redis Directly

```bash
# Connect to Redis CLI
docker exec -it redis-local redis-cli

# List all cached keys
KEYS *

# Read a cached value
GET ProductCacheApi:products:all

# Check remaining TTL (seconds)
TTL ProductCacheApi:products:all

# Watch all Redis commands in real time
MONITOR

# Manually delete a key (simulate expiry)
DEL ProductCacheApi:products:all
```

### VS Code REST Client

Create a `test.http` file in the project root:

```http
### Get all products
GET https://localhost:5001/api/products

### Get product by ID
GET https://localhost:5001/api/products/1

### Create product
POST https://localhost:5001/api/products
Content-Type: application/json

{
  "name": "USB-C Hub",
  "price": 79.99,
  "category": "Accessories"
}

### Delete product
DELETE https://localhost:5001/api/products/1
```

---

## ☁️ Deployment

### Option A — Azure CLI (Step by Step)

```bash
# 1. Login
az login

# 2. Create resource group
az group create --name ProductCacheRG --location eastus

# 3. Create Azure Cache for Redis (Basic C0 — lowest cost for dev/test)
az redis create \
  --resource-group ProductCacheRG \
  --name productcache-yourname \
  --location eastus \
  --sku Basic \
  --vm-size C0

# 4. Get the Redis connection key
az redis list-keys \
  --resource-group ProductCacheRG \
  --name productcache-yourname

# 5. Create App Service plan
az appservice plan create \
  --name ProductCachePlan \
  --resource-group ProductCacheRG \
  --sku F1 --is-linux

# 6. Create Web App (.NET 8)
az webapp create \
  --name productcacheapi-yourname \
  --resource-group ProductCacheRG \
  --plan ProductCachePlan \
  --runtime "DOTNETCORE:8.0"

# 7. Inject Redis connection string securely (never hardcode!)
az webapp config appsettings set \
  --name productcacheapi-yourname \
  --resource-group ProductCacheRG \
  --settings "ConnectionStrings__Redis=productcache-yourname.redis.cache.windows.net:6380,password=YOUR_KEY,ssl=True,abortConnect=False"

# 8. Build and deploy
dotnet publish -c Release -o ./publish
az webapp deployment source config-zip \
  --src ./publish.zip \
  --name productcacheapi-yourname \
  --resource-group ProductCacheRG
```

### Option B — GitHub Actions CI/CD (Recommended)

The pipeline is pre-configured in `.github/workflows/deploy.yml`. Deployes automatically on every push to `main`.

**One-time setup:**
1. Azure Portal → Your Web App → **Get publish profile** → Download the file
2. GitHub → **Settings → Secrets → Actions** → New secret
3. Name: `AZURE_WEBAPP_PUBLISH_PROFILE`, Value: paste the downloaded content

Every `git push` to `main` now triggers automatic deployment. ✅

> ⚠️ **SSL is required on Azure:** Azure Cache for Redis enforces SSL on port **6380**. Local Docker uses port **6379** without SSL. Always include `ssl=True` in the production connection string.

---

## 📡 How to Use the API

After deployment, your base URL is:
```
https://productcacheapi-yourname.azurewebsites.net/api
```

### From JavaScript / React / Vue

```javascript
const BASE = "https://productcacheapi-yourname.azurewebsites.net/api";

// GET all products
const res  = await fetch(`${BASE}/products`);
const { data } = await res.json();

// POST create product
await fetch(`${BASE}/products`, {
  method: "POST",
  headers: { "Content-Type": "application/json" },
  body: JSON.stringify({ name: "Monitor", price: 399.99, category: "Electronics" })
});

// DELETE product
await fetch(`${BASE}/products/5`, { method: "DELETE" });
```

### From Python

```python
import requests

BASE = "https://productcacheapi-yourname.azurewebsites.net/api"

# GET all products
products = requests.get(f"{BASE}/products").json()["data"]

# POST create product
requests.post(f"{BASE}/products",
              json={"name": "Monitor", "price": 399.99, "category": "Electronics"})

# DELETE product
requests.delete(f"{BASE}/products/5")
```

### From C# (.NET)

```csharp
using System.Net.Http.Json;

var client = new HttpClient { BaseAddress = new Uri("https://productcacheapi-yourname.azurewebsites.net") };

// GET
var result = await client.GetFromJsonAsync<ProductResponse>("/api/products");

// POST
await client.PostAsJsonAsync("/api/products",
    new { Name = "Monitor", Price = 399.99, Category = "Electronics" });

// DELETE
await client.DeleteAsync("/api/products/5");
```

---

## 🏗 Architecture

```
Client (Browser / App / Service)
         │
         ▼  HTTP Request
┌──────────────────────────┐
│   ProductsController      │  ← Handles HTTP, delegates to cache service
└──────────┬───────────────┘
           │
           ▼
┌──────────────────────────┐
│   ICacheService           │  ← Abstract interface (easy to swap/mock/test)
│   RedisCacheService       │  ← StackExchange.Redis implementation
└──────────┬───────────────┘
           │
    ┌──────┴──────┐
    ▼             ▼
┌─────────┐  ┌──────────┐
│  Redis  │  │ Database │  ← Redis checked first; DB only on cache miss
│  Cache  │  │ (DB)     │
└─────────┘  └──────────┘
```

**Cache Flow:**
1. Request arrives → check Redis
2. **Cache HIT** → return data immediately (~1ms)
3. **Cache MISS** → query DB → store in Redis with TTL → return data (~200ms)
4. On write → update DB → invalidate (or update) cache keys

**Key Naming Convention:**
```
products:all          → full product list
products:{id}         → single product by ID
lock:products:all     → distributed lock key
rate:{ip}:{minute}    → rate limiting counter
```

---

## ✅ Best Practices Applied

| Practice | Implementation |
|----------|---------------|
| **Generic cache service** | `ICacheService<T>` works with any data type — not product-specific |
| **Fail-open pattern** | Every Redis call is wrapped in try/catch; falls back to DB on error |
| **TTL on every key** | `DefaultTTLMinutes` config, no infinite TTLs |
| **Key namespacing** | `InstanceName = "ProductCacheApi:"` in config isolates keys per app |
| **Singleton multiplexer** | `IConnectionMultiplexer` registered as Singleton — thread-safe, reused |
| **SSL on Azure** | `ssl=True,abortConnect=False` in all production connection strings |
| **Structured logging** | `Cache HIT/MISS: {Key}` logged at Debug level for hit-ratio monitoring |
| **No secrets in code** | Connection strings injected via Azure App Settings at runtime |
| **Cache invalidation on write** | Create and Delete both remove affected keys immediately |
| **CI/CD pipeline** | GitHub Actions deploys on push to main — no manual deployments |

---

## 🤝 Contributing

1. Fork the repository
2. Create a feature branch: `git checkout -b feature/your-feature`
3. Commit your changes: `git commit -m 'feat: add your feature'`
4. Push to the branch: `git push origin feature/your-feature`
5. Open a Pull Request

---

## 📄 License

This project is licensed under the MIT License — see the [LICENSE](LICENSE) file for details.

---

<div align="center">
  Built with ⚡ Redis · .NET 8 · Azure Cache for Redis · StackExchange.Redis
</div>

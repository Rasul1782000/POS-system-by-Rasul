# Bab Al Awir Supermarket POS

A desktop-ready Point of Sale (POS) system for a supermarket/grocery workflow, built with an **ASP.NET Core (.NET 10) backend** and an **Angular** frontend. The app supports barcode/SKU scanning, cart checkout, bill creation, QR receipt payloads, and Windows desktop packaging.

## What this project includes

- **POS checkout flow**: scan items, add to cart, calculate VAT/total, complete payment.
- **Product catalog**: products with SKU/barcode, category, pricing, stock, and low-stock thresholds.
- **Barcode scanning**: scan lookup by barcode/SKU (`/api/pos/items/scan/{code}`) with status handling (found, weighted, out of stock, inactive, not found).
- **Billing**: creates bills with line items, totals, payment method, and QR code data.
- **Stock updates**: stock is deducted on checkout (atomic SQL update) and updates are broadcast via SignalR.
- **Auth (basic)**: admin login endpoint + seeded default admin user.
- **Hardware integration (Windows)**: receipt printing and cash-drawer kick via Windows RAW printing (ESC/POS).
- **Desktop packaging**: Photino desktop shell (`Pos.Desktop`) that launches the API and opens the POS in a native window.

## Tech stack

### Backend (`backend-dotnet/`)
- .NET 10 / ASP.NET Core Web API
- Entity Framework Core + SQL Server (LocalDB by default)
- SignalR (real-time stock updates)
- QRCoder + QuestPDF/ESCPOS-related services (receipt/QR support)
- Swagger/OpenAPI (development)

### Frontend (`frontend-angular/`)
- Angular 21 (standalone components)
- TypeScript
- RxJS

### Desktop
- `backend-dotnet/Pos.Desktop` (Photino.NET) — native desktop wrapper for the web app

## Project structure

```text
.
├── backend-dotnet/
│   ├── Pos.Api/            # ASP.NET Core API + serves built frontend from wwwroot
│   ├── Pos.Desktop/        # Photino desktop shell (Windows desktop EXE)
│   └── PosBackend.slnx     # .NET solution
├── frontend-angular/       # Angular frontend source
└── devops/
    ├── docker/             # API, frontend, and legacy PHP Dockerfiles
    ├── infra/
    │   ├── terraform/      # Floci Azure (default) + real Azure overrides
    │   └── ansible/        # Build/deploy node provisioning
    ├── k8s/                # Namespace, ConfigMap/Secret, Deployments, Services
    └── Jenkinsfile         # Build, test, Docker, Terraform, gated K8s rollout
```

## Prerequisites

- **.NET SDK 10.0** (project targets `net10.0`)
- **Node.js + npm** (for Angular frontend)
- **SQL Server LocalDB** (default connection) or a SQL Server instance
- **Windows** (for desktop shell / receipt printing / cash drawer integration)

## Quick start (development)

### 0) One-command dev start (recommended)

```powershell
.\start-dev.ps1
```

Starts both the API and the Angular dev server as detached background processes, with logs in `.dev-logs/`.

### 1) Run the backend API

```powershell
cd backend-dotnet/Pos.Api
dotnet run --no-launch-profile
```

API: `https://localhost:5002`  
Health check: `https://localhost:5002/health`  
Swagger: `https://localhost:5002/swagger` (Development environment only)

> The API uses the ASP.NET Core HTTPS development certificate. If the browser warns about it, run `dotnet dev-certs https --trust` once in an administrator terminal (or click through the warning for local-only dev).

### 2) Run the frontend (Angular dev server)

```powershell
cd frontend-angular
npm install
npm start -- --host 127.0.0.1 --port 4200
```

Frontend: `http://127.0.0.1:4200`

> The frontend uses a relative `/api` base URL (`frontend-angular/src/environments/environment.ts`); `frontend-angular/proxy.conf.json` proxies `/api` to `https://localhost:5002`. Unknown `/api` paths return JSON 404, while the backend root serves the built Angular app via SPA fallback.

## Default seeded admin (local/dev)

On startup, the API ensures the database is created and seeds a default admin user if missing:

- **Email:** `admin@supermarket.com`
- **Password:** `Admin123!`

## Main API endpoints (sample)

- `GET /health` — service health
- `POST /api/auth/login` — login
- `GET /api/products` — list products
- `POST /api/products` — create product
- `GET /api/pos/items/scan/{code}` — scan barcode/SKU
- `POST /api/pos/bills` — checkout/create bill
- `GET /api/pos/bills` — list recent bills
- `GET /api/hardware/status` — printer/drawer status
- `POST /api/hardware/receipt/print` — print receipt
- `POST /api/hardware/drawer/open` — open cash drawer

## Build (production)

### Build frontend

```powershell
cd frontend-angular
npm run build
```

### Build backend

```powershell
cd backend-dotnet
dotnet build .\PosBackend.slnx -c Release
```

## Create a Windows desktop EXE (Photino)

From the project root:

```powershell
# 1) Build Angular
cd .\frontend-angular
npm run build

# 2) Copy Angular build output to API wwwroot
robocopy .\dist\frontend-angular\browser ..\backend-dotnet\Pos.Api\wwwroot /MIR

# 3) Publish API (self-contained)
cd ..
dotnet publish .\backend-dotnet\Pos.Api\Pos.Api.csproj -c Release -r win-x64 --self-contained true -o .\backend-dotnet\publish\desktop-app

# 4) Publish desktop shell into the same folder
dotnet publish .\backend-dotnet\Pos.Desktop\Pos.Desktop.csproj -c Release -r win-x64 --self-contained true -o .\backend-dotnet\publish\desktop-app
```

Run:

```powershell
.\backend-dotnet\publish\desktop-app\Pos.Desktop.exe
```

> Keep `Pos.Desktop.exe` and `Pos.Api.exe` in the same published folder.

## Notes

- The app uses `EnsureCreated()` on startup (no EF migrations workflow in this repo).
- Receipt printing/cash drawer uses Windows printer APIs; hardware features require a compatible Windows printer setup.
- If you clean `bin/obj` while the API is running, restart the API (`dotnet run`) so dependencies are rebuilt.
- Storefront (showcase) pages call `/api/storefront/*` through `frontend-angular/src/app/core/api.service.ts`. Products and categories come live from `PosDb`; the other static content is served from `backend-dotnet/Pos.Api/Data/storefront.json`, generated from the legacy `backend-dotnet/config/dummy.php`. To regenerate (run from `backend-dotnet/`):
  ```powershell
  php -r '$d=require "./config/dummy.php"; file_put_contents("./Pos.Api/Data/storefront.json", json_encode($d, JSON_UNESCAPED_UNICODE|JSON_UNESCAPED_SLASHES|JSON_PRETTY_PRINT));'
  ```
- After changing Angular code, rebuild and sync the backend-hosted copy so `https://localhost:5002` serves the current UI:
  ```powershell
  cd .\frontend-angular
  npm run build
  robocopy .\dist\frontend-angular\browser ..\backend-dotnet\Pos.Api\wwwroot /MIR
  ```

## CI/CD + Infrastructure (Docker / Kubernetes)

`Jenkinsfile` (repository root) is a multi-stage declarative pipeline for a
**Linux** Jenkins agent with Docker Compose, .NET SDK 10, Node 24, Python 3, and
Trivy. Configure the job as **Pipeline script from SCM** (Git, `*/main`, script
path `Jenkinsfile`) and add a Secret text credential named `pos-ci-sql-password`
for the temporary CI database.

The pipeline checks the database first using an isolated SQL Server, audits NuGet
and npm dependencies, scans source/secrets/infrastructure, runs backend and
frontend unit tests, and builds a single `pos-system` image. The combined image
contains the Angular production bundle served by the .NET API. CI then starts it
against the temporary database and verifies the UI, 10 image-backed products,
10 completed transactions, persisted totals, and stock updates. It scans the
image before optional registry publishing or an approval-gated Kubernetes rollout.

The Docker image is a web/API runtime, not the native Photino Windows desktop
shell. To build and open the combined UI locally:

```powershell
docker build -t pos-system:local -f devops/docker/pos-system.Dockerfile .
docker run --rm -p 8080:8080 pos-system:local
```

Open `http://localhost:8080`. Kubernetes manifests live in `devops/k8s/`
(`kubectl apply -k devops/k8s/`). Terraform and Ansible documentation remains in
`devops/infra/`.

## License

No license file is currently included in this repository.

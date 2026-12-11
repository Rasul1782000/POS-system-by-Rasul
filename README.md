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

### Backend (`backend/`)
- .NET 10 / ASP.NET Core Web API
- Entity Framework Core + SQL Server (LocalDB by default)
- SignalR (real-time stock updates)
- QRCoder + QuestPDF/ESCPOS-related services (receipt/QR support)
- Swagger/OpenAPI (development)

### Frontend (`frontend/`)
- Angular 21 (standalone components)
- TypeScript
- RxJS

### Desktop
- `backend/Pos.Desktop` (Photino.NET) — native desktop wrapper for the web app

## Project structure

```text
.
├── backend/
│   ├── Pos.Api/            # ASP.NET Core API + serves built frontend from wwwroot
│   ├── Pos.Desktop/        # Photino desktop shell (Windows desktop EXE)
│   └── PosBackend.slnx     # .NET solution
└── frontend/               # Angular frontend source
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
cd backend/Pos.Api
dotnet run --no-launch-profile
```

API: `https://localhost:5002`  
Health check: `https://localhost:5002/health`  
Swagger: `https://localhost:5002/swagger` (Development environment only)

> The API uses the ASP.NET Core HTTPS development certificate. If the browser warns about it, run `dotnet dev-certs https --trust` once in an administrator terminal (or click through the warning for local-only dev).

### 2) Run the frontend (Angular dev server)

```powershell
cd frontend
npm install
npm start -- --host 127.0.0.1 --port 4200
```

Frontend: `http://127.0.0.1:4200`

> The frontend uses a relative `/api` base URL (`frontend/src/environments/environment.ts`); `frontend/proxy.conf.json` proxies `/api` to `https://localhost:5002`. Unknown `/api` paths return JSON 404, while the backend root serves the built Angular app via SPA fallback.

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
cd frontend
npm run build
```

### Build backend

```powershell
cd backend
dotnet build .\PosBackend.slnx -c Release
```

## Create a Windows desktop EXE (Photino)

From the project root:

```powershell
# 1) Build Angular
cd .\frontend
npm run build

# 2) Copy Angular build output to API wwwroot
robocopy .\dist\frontend-angular\browser ..\backend\Pos.Api\wwwroot /MIR

# 3) Publish API (self-contained)
cd ..
dotnet publish .\backend\Pos.Api\Pos.Api.csproj -c Release -r win-x64 --self-contained true -o .\backend\publish\desktop-app

# 4) Publish desktop shell into the same folder
dotnet publish .\backend\Pos.Desktop\Pos.Desktop.csproj -c Release -r win-x64 --self-contained true -o .\backend\publish\desktop-app
```

Run:

```powershell
.\backend\publish\desktop-app\Pos.Desktop.exe
```

> Keep `Pos.Desktop.exe` and `Pos.Api.exe` in the same published folder.

## Notes

- The app uses `EnsureCreated()` on startup (no EF migrations workflow in this repo).
- Receipt printing/cash drawer uses Windows printer APIs; hardware features require a compatible Windows printer setup.
- If you clean `bin/obj` while the API is running, restart the API (`dotnet run`) so dependencies are rebuilt.
- Storefront (showcase) pages call `/api/storefront/*` through `frontend/src/app/core/api.service.ts`. Products and categories come live from `PosDb`; the other static content is served from `backend/Pos.Api/Data/storefront.json`, generated from the legacy `backend/config/dummy.php`. To regenerate (run from `backend/`):
  ```powershell
  php -r '$d=require "./config/dummy.php"; file_put_contents("./Pos.Api/Data/storefront.json", json_encode($d, JSON_UNESCAPED_UNICODE|JSON_UNESCAPED_SLASHES|JSON_PRETTY_PRINT));'
  ```
- After changing Angular code, rebuild and sync the backend-hosted copy so `https://localhost:5002` serves the current UI:
  ```powershell
  cd .\frontend
  npm run build
  robocopy .\dist\frontend-angular\browser ..\backend\Pos.Api\wwwroot /MIR
  ```

## License

No license file is currently included in this repository.

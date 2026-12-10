import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../../services/api.service';
import { CartItem, Product } from '../../services/pos.models';
import { environment } from '../../../environments/environment';
import { SidebarComponent } from '../../components/sidebar/sidebar';

@Component({
  selector: 'app-pos-page',
  standalone: true,
  imports: [CommonModule, FormsModule, SidebarComponent],
  templateUrl: './pos.html',
  styleUrl: './pos.scss',
})
export class PosPageComponent implements OnInit {
  private api = inject(ApiService);

  products: Product[] = [];
  cart: CartItem[] = [];
  search = '';
  manualCode = '';
  activeCategory = 'All';
  loading = true;
  loadError: string | null = null;
  scanMessage: string | null = null;
  scanTone: 'ok' | 'warn' | '' = '';
  paymentMethod: 'cash' | 'card' | 'qr' | 'transfer' | null = null;
  checkingOut = false;
  paymentError: string | null = null;
  lastBillId = '';
  lastBillTotal = 0;
  hardwareStatus = '';
  previewProduct: Product | null = null;
  private lastScan = { code: '', time: 0 };

  ngOnInit(): void {
    this.loadProducts();
    this.loadHardwareStatus();
  }

  get categories(): string[] {
    return Array.from(new Set(this.products.map(p => p.categoryId).filter((c): c is string => !!c)));
  }

  get filteredProducts(): Product[] {
    const q = this.search.toLowerCase().trim();
    return this.products.filter(p => {
      const matchSearch = !q || p.name.toLowerCase().includes(q) || (p.sku || '').toLowerCase().includes(q) || (p.barcode || '').toLowerCase().includes(q);
      const matchCategory = this.activeCategory === 'All' || p.categoryId === this.activeCategory;
      return matchSearch && matchCategory;
    });
  }

  trackByCategory = (_: number, c: string) => c;
  trackByProductId = (_: number, p: Product) => p.id;
  trackByCartId = (_: number, item: CartItem) => item.id;

  get subtotal(): number {
    return this.cart.reduce((sum, i) => sum + i.price * i.quantity, 0);
  }
  get tax(): number { return this.subtotal * 0.05; }
  get grandTotal(): number { return this.subtotal + this.tax; }
  get itemCount(): number { return this.cart.reduce((a, i) => a + i.quantity, 0); }

  loadProducts(): void {
    this.loading = true;
    this.loadError = null;
    this.api.getProducts().subscribe({
      next: (data) => { this.products = data; this.loading = false; },
      error: (err) => {
        console.error(err);
        this.loadError = 'Unable to load products. Please make sure the POS server is running and try again.';
        this.products = [];
        this.loading = false;
      }
    });
  }

  loadHardwareStatus(): void {
    this.api.getHardwareStatus().subscribe({
      next: (s) => this.hardwareStatus = s?.message ? `Printer: ${s.printerName}` : 'Printer status loaded.',
      error: () => this.hardwareStatus = 'Printer/drawer status unavailable (backend not ready).'
    });
  }

  addProduct(product: Product): void {
    const existing = this.cart.find(i => i.id === product.id);
    if (existing) {
      existing.quantity += 1;
    } else {
      this.cart.push({
        id: product.id,
        name: product.name,
        price: product.price.sell,
        quantity: 1,
        categoryId: product.categoryId,
        unitName: product.unitName,
        imageUrl: product.imageUrl,
        sku: product.sku,
      });
    }
  }

  changeQty(id: string, delta: number): void {
    const item = this.cart.find(i => i.id === id);
    if (!item) return;
    item.quantity += delta;
    if (item.quantity <= 0) this.cart = this.cart.filter(i => i.id !== id);
  }

  clearCart(): void { this.cart = []; this.paymentError = null; }

  scanManual(): void {
    const code = this.manualCode.trim();
    if (!code) return;
    const now = Date.now();
    if (this.lastScan.code === code && now - this.lastScan.time < 300) return;
    this.lastScan = { code, time: now };

    this.api.scanItem(code).subscribe({
      next: (res) => {
        if ((res.status === 'FOUND' || res.status === 'FOUND_WEIGHTED') && res.item) {
          const item = res.item;
          const product = this.products.find(p => p.id === item.productId);
          this.addProduct({
            id: item.productId,
            name: item.name,
            sku: item.sku,
            categoryId: item.categoryName,
            unitName: item.unitName,
            barcode: item.barcode,
            packMultiplier: item.packMultiplier,
            imageUrl: product?.imageUrl,
            price: { sell: item.unitPrice, cost: 0 },
            stock: { quantity: item.stockQuantity, threshold: item.stockThreshold },
            active: true,
          });
          this.scanMessage = res.warnings?.length ? res.warnings.join(' ') : `Added: ${item.name}`;
          this.scanTone = 'ok';
          this.manualCode = '';
        } else {
          this.scanMessage = res.warnings?.[0] || `${res.status} - item cannot be added.`;
          this.scanTone = 'warn';
        }
      },
      error: (err) => {
        const data = err?.error;
        if (err?.status === 404) this.scanMessage = 'Barcode not recognized.';
        else if (err?.status === 409) this.scanMessage = (typeof data === 'object' && data?.warnings?.[0]) ? data.warnings[0] : 'Item cannot be sold.';
        else this.scanMessage = 'Scan lookup failed. Ensure backend is running.';
        this.scanTone = 'warn';
      }
    });
  }

  openDrawer(): void {
    this.api.openCashDrawer().subscribe({
      next: (r) => { this.scanMessage = r?.message || 'Cash drawer command sent.'; this.scanTone = 'ok'; this.paymentError = null; },
      error: (e) => { this.paymentError = e?.error?.message || e?.message || 'Failed to open cash drawer.'; }
    });
  }

  printLastReceipt(): void {
    if (!this.lastBillId) return;
    this.api.printReceipt(this.lastBillId, false).subscribe({
      next: (r) => { this.scanMessage = r?.message || 'Receipt printed.'; this.scanTone = 'ok'; this.paymentError = null; },
      error: (e) => { this.paymentError = e?.error?.message || e?.message || 'Failed to print receipt.'; }
    });
  }

  checkout(): void {
    if (!this.paymentMethod || this.cart.length === 0 || this.checkingOut) return;
    this.checkingOut = true;
    this.paymentError = null;
    const method = this.paymentMethod;
    this.api.checkout({
      storeId: 'default',
      paymentMethod: method,
      discount: 0,
      lines: this.cart.map(i => ({ productId: i.id, quantity: i.quantity, unitPrice: i.price }))
    }).subscribe({
      next: (res) => {
        this.lastBillId = res.billId;
        this.lastBillTotal = res.total;
        this.cart = [];
        this.paymentMethod = null;
        this.checkingOut = false;
        this.scanMessage = `Payment successful. Bill ${res.billId}. Printing receipt...`;
        this.scanTone = 'ok';
        this.loadProducts();

        // Hardware: print receipt (and open drawer for cash) after successful bill save.
        this.api.printReceipt(res.billId, method === 'cash').subscribe({
          next: () => {
            this.scanMessage = method === 'cash'
              ? `Payment successful. Bill ${res.billId} (receipt printed, cash drawer triggered).`
              : `Payment successful. Bill ${res.billId} (receipt printed).`;
            this.scanTone = 'ok';
          },
          error: (e) => {
            // Bill is already saved; report hardware issue separately.
            this.paymentError = `Bill saved, but print/drawer failed: ${e?.error?.message || e?.message || 'printer error'}`;
          }
        });
      },
      error: (err) => {
        const data = err?.error;
        this.paymentError = typeof data === 'string' ? data : (data?.warnings?.[0] || data?.title || 'Checkout failed. Please try again.');
        this.checkingOut = false;
      }
    });
  }

  resolveImageUrl(url: string): string {
    if (!url) return '';
    if (/^(https?:)?\/\//i.test(url) || url.startsWith('data:') || url.startsWith('blob:')) return url;
    const apiBase = (environment.apiBaseUrl || '').replace(/\/+$/, '');
    const origin = apiBase.replace(/\/api$/i, '');
    return url.startsWith('/') ? `${origin}${url}` : `${origin}/${url}`;
  }

  openImage(product: Product, event?: Event): void {
    event?.stopPropagation();
    if (!product.imageUrl) return;
    this.previewProduct = product;
  }

  closeImage(): void {
    this.previewProduct = null;
  }

  formatAed(value: number): string {
    return `AED ${value.toFixed(2)}`;
  }

  emoji(category?: string): string {
    const map: Record<string, string> = {
      'Dairy & Eggs': '🥛',
      'Bakery': '🥖',
      'Fresh Produce': '🥬',
      'Meat & Seafood': '🥩',
      'Pantry': '🛒',
      'Frozen Foods': '🧊',
      'Beverages': '🥤',
      'Snacks': '🍪',
      'Household': '🧴'
    };
    return (category && map[category]) || '🛍️';
  }
  unitLabel(unit?: string): string {
    if (!unit || unit === 'Each') return 'Each';
    return unit === 'kg' || unit === 'L' ? `per ${unit}` : unit;
  }
}

export interface Price { sell: number; cost: number; }
export interface Stock { quantity: number; threshold: number; }

export interface Product {
  id: string;
  name: string;
  price: Price;
  stock: Stock;
  categoryId: string;
  sku: string;
  barcode?: string;
  unitName?: string;
  packMultiplier?: number;
  imageUrl?: string;
  active: boolean;
}

export interface ScanItem {
  productId: string;
  variantId: string | null;
  sku: string;
  barcode: string;
  name: string;
  categoryName: string;
  unitName: string;
  packMultiplier: number;
  unitPrice: number;
  taxRate: number;
  taxInclusive: boolean;
  stockQuantity: number;
  stockThreshold: number;
  isLowStock: boolean;
  allowNegativeStock: boolean;
}

export interface ScanItemResponse {
  status: 'FOUND' | 'FOUND_WEIGHTED' | 'SELECT_VARIANT' | 'OUT_OF_STOCK' | 'INACTIVE_ITEM' | 'NOT_FOUND';
  scannedCode: string;
  item?: ScanItem;
  variants?: { id: string; name: string }[];
  warnings?: string[];
  lineTotal?: number;
}

export interface CartItem {
  id: string;
  name: string;
  price: number;
  quantity: number;
  categoryId?: string;
  unitName?: string;
  imageUrl?: string;
  sku?: string;
}

export interface CheckoutRequest {
  storeId?: string;
  paymentMethod: string;
  discount?: number;
  lines: {
    productId: string;
    variantId?: string | null;
    quantity: number;
    packMultiplier?: number;
    unitPrice: number;
  }[];
}

export interface CheckoutResponse {
  billId: string;
  subtotal: number;
  tax: number;
  discount: number;
  total: number;
  qrPayload: string;
  qrDataUri: string | null;
}
export interface HardwareStatus {
  printerConfigured: boolean;
  printerName: string;
  cashDrawerEnabled: boolean;
  message: string;
}

export interface BillSummary {
  id: string;
  storeId: string;
  createdAt: string;
  subtotal: number;
  tax: number;
  discount: number;
  total: number;
  paymentMethod: string;
  itemCount: number;
}

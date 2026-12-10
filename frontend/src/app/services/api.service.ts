import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { BillSummary, CheckoutRequest, CheckoutResponse, Product, ScanItemResponse } from './pos.models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);
  private base = environment.apiBaseUrl;

  getProducts(storeId = 'default'): Observable<Product[]> {
    return this.http.get<Product[]>(`${this.base}/products`, { params: { storeId } });
  }

  scanItem(code: string, storeId = 'default'): Observable<ScanItemResponse> {
    return this.http.get<ScanItemResponse>(`${this.base}/pos/items/scan/${encodeURIComponent(code)}`, {
      params: { storeId }
    });
  }

  checkout(payload: CheckoutRequest): Observable<CheckoutResponse> {
    return this.http.post<CheckoutResponse>(`${this.base}/pos/bills`, payload);
  }

  getHardwareStatus(): Observable<any> {
    return this.http.get<any>(`${this.base}/hardware/status`);
  }

  openCashDrawer(): Observable<any> {
    return this.http.post<any>(`${this.base}/hardware/drawer/open`, {});
  }

  printReceipt(billId: string, openCashDrawer = false): Observable<any> {
    return this.http.post<any>(`${this.base}/hardware/receipt/print`, { billId, openCashDrawer });
  }

  getBills(take = 50): Observable<BillSummary[]> {
    return this.http.get<BillSummary[]>(`${this.base}/pos/bills`, { params: { take } });
  }
}

import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ApiService } from '../../services/api.service';
import { BillSummary } from '../../services/pos.models';
import { SidebarComponent } from '../../components/sidebar/sidebar';

@Component({
  selector: 'app-bills-page',
  standalone: true,
  imports: [CommonModule, SidebarComponent],
  templateUrl: './bills.html',
  styleUrl: './bills.scss',
})
export class BillsPageComponent implements OnInit {
  private api = inject(ApiService);

  bills: BillSummary[] = [];
  loading = true;
  error: string | null = null;
  message: string | null = null;

  ngOnInit(): void {
    this.loadBills();
  }

  loadBills(): void {
    this.loading = true;
    this.error = null;
    this.api.getBills(100).subscribe({
      next: (data) => { this.bills = data ?? []; this.loading = false; },
      error: () => { this.error = 'Unable to load bills. Please make sure the POS server is running.'; this.loading = false; }
    });
  }

  printBill(bill: BillSummary): void {
    this.message = null;
    this.api.printReceipt(bill.id, false).subscribe({
      next: (r) => { this.message = r?.message || `Receipt sent for ${bill.id}.`; },
      error: (e) => { this.message = e?.error?.message || e?.message || 'Failed to print receipt.'; }
    });
  }

  formatAed(value: number): string {
    return `AED ${Number(value || 0).toFixed(2)}`;
  }

  formatDate(value: string): string {
    const d = new Date(value);
    if (Number.isNaN(d.getTime())) return value;
    return d.toLocaleString();
  }

  trackByBillId = (_: number, b: BillSummary) => b.id;
}

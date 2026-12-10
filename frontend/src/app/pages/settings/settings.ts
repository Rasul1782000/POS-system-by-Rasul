import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ApiService } from '../../services/api.service';
import { SidebarComponent } from '../../components/sidebar/sidebar';
import { environment } from '../../../environments/environment';

@Component({
  selector: 'app-settings-page',
  standalone: true,
  imports: [CommonModule, SidebarComponent],
  templateUrl: './settings.html',
  styleUrl: './settings.scss',
})
export class SettingsPageComponent implements OnInit {
  private api = inject(ApiService);

  apiBaseUrl = environment.apiBaseUrl;
  hardware: any = null;
  hardwareError: string | null = null;
  loading = true;

  ngOnInit(): void {
    this.loadHardware();
  }

  loadHardware(): void {
    this.loading = true;
    this.hardwareError = null;
    this.api.getHardwareStatus().subscribe({
      next: (s) => { this.hardware = s; this.loading = false; },
      error: () => { this.hardwareError = 'Unable to reach hardware status endpoint.'; this.loading = false; }
    });
  }

  openDrawer(): void {
    this.api.openCashDrawer().subscribe({
      next: (r) => { this.hardwareError = null; alert(r?.message || 'Cash drawer command sent.'); },
      error: (e) => { this.hardwareError = e?.error?.message || e?.message || 'Failed to open cash drawer.'; }
    });
  }
}

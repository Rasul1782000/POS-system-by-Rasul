import { Routes } from '@angular/router';
import { PosPageComponent } from './pages/pos/pos';
import { BillsPageComponent } from './pages/bills/bills';
import { SettingsPageComponent } from './pages/settings/settings';

export const routes: Routes = [
  { path: '', component: PosPageComponent },
  { path: 'bills', component: BillsPageComponent },
  { path: 'settings', component: SettingsPageComponent },
  { path: '**', redirectTo: '' },
];

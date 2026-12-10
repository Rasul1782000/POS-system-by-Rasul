import { Routes } from '@angular/router';
import { PosPageComponent } from './pages/pos/pos';

export const routes: Routes = [
  { path: '', component: PosPageComponent },
  { path: '**', redirectTo: '' },
];

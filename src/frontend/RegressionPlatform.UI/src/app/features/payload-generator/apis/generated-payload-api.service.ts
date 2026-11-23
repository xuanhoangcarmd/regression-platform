import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../../../environments/environment';
import { IGeneratedPayload } from '../models/generated-payload.model';

/** HTTP access to payloads shared by link (`/api/payloads/{token}`). */
@Injectable({ providedIn: 'root' })
export class GeneratedPayloadApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/payloads`;

  /** The payload behind a link token; 404 once it has expired (about 5 minutes). */
  getByToken(token: string): Observable<IGeneratedPayload> {
    return this.http.get<IGeneratedPayload>(`${this.baseUrl}/${encodeURIComponent(token)}`);
  }
}

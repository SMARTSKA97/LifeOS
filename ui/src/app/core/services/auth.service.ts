import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, switchMap, tap } from 'rxjs';

export interface FormTokenResponse {
  field: string;
  token: string;
}

export interface InitiateRegistrationPayload {
  name: string;
  dateOfBirth: string;
  email: string;
  userName: string;
  password: string;
  confirmation: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private cachedToken: FormTokenResponse | null = null;

  getFormToken(forceRefresh = false): Observable<FormTokenResponse> {
    if (this.cachedToken && !forceRefresh) {
      return new Observable<FormTokenResponse>(observer => {
        observer.next(this.cachedToken!);
        observer.complete();
      });
    }
    return this.http.get<FormTokenResponse>('/login/form').pipe(
      tap(token => {
        this.cachedToken = token;
      })
    );
  }

  signIn(identifier: string, password: string, returnUrl: string): Observable<{ returnUrl: string }> {
    return this.getFormToken().pipe(
      switchMap(antiforgery => {
        const body = new URLSearchParams();
        body.set(antiforgery.field, antiforgery.token);
        body.set('username', identifier);
        body.set('password', password);
        body.set('returnUrl', returnUrl);
        return this.http.post<{ returnUrl: string }>('/login', body.toString(), {
          headers: new HttpHeaders({ 'Content-Type': 'application/x-www-form-urlencoded;charset=UTF-8' })
        });
      })
    );
  }

  checkEmail(email: string): Observable<{ available: boolean }> {
    const params = new HttpParams().set('email', email);
    return this.http.get<{ available: boolean }>('/api/auth/check-email', { params });
  }

  checkUsername(username: string): Observable<{ available: boolean }> {
    const params = new HttpParams().set('username', username);
    return this.http.get<{ available: boolean }>('/api/auth/check-username', { params });
  }

  initiateRegistration(payload: InitiateRegistrationPayload): Observable<{ message: string }> {
    return this.postWithCsrf<{ message: string }>('/api/auth/register', payload);
  }

  verifyRegistration(email: string, otp: string, returnUrl: string): Observable<{ returnUrl: string }> {
    return this.postWithCsrf<{ returnUrl: string }>('/api/auth/verify-registration', { email, otp, returnUrl });
  }

  forgotPassword(email: string): Observable<{ message: string }> {
    return this.postWithCsrf<{ message: string }>('/api/auth/forgot-password', { email });
  }

  verifyResetOtp(email: string, otp: string): Observable<{ verified: boolean }> {
    return this.postWithCsrf<{ verified: boolean }>('/api/auth/verify-otp', { email, otp });
  }

  resetPassword(
    email: string,
    otp: string,
    newPassword: string,
    confirmation: string
  ): Observable<{ message: string }> {
    return this.postWithCsrf<{ message: string }>('/api/auth/reset-password', {
      email,
      otp,
      newPassword,
      confirmation
    });
  }

  private postWithCsrf<T>(url: string, body: unknown): Observable<T> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.post<T>(url, body, {
          headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token })
        })
      )
    );
  }
}

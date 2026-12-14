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

export interface SessionUser {
  id: string;
  userName: string;
  name?: string | null;
  email?: string | null;
  isLocked?: boolean;
  hasPasscode?: boolean;
  roles?: string[];
}

export interface UserSessionInfo {
  sessionId: string;
  device: string;
  ipAddress: string;
  createdUtc: string;
  lastActiveUtc: string;
  isLocked: boolean;
  isCurrent: boolean;
}

export interface TwoFactorSetupInfo {
  isEnabled: boolean;
  sharedKey?: string | null;
  authenticatorUri?: string | null;
  recoveryCodesRemaining: number;
}

export interface UserPreferences {
  theme: string;
  timeZone: string;
  defaultApp?: string | null;
  lockTimeoutMinutes: number;
}

export interface FeedbackItem {
  id: string;
  appId: string;
  authorName: string;
  title: string;
  description: string;
  category: string;
  status: string;
  voteCount: number;
  commentCount: number;
  hasVoted: boolean;
  createdUtc: string;
  targetRelease?: string | null;
}

export interface RoadmapMilestone {
  id: string;
  releaseKey: string;
  title: string;
  timeframe: string;
  appId: string;
  summary: string;
  status: string;
  sortOrder: number;
  updatedUtc: string;
  targetDate?: string | null;
  shippedDate?: string | null;
}

export interface RoadmapPhaseView {
  milestone: RoadmapMilestone;
  linkedFeedback: FeedbackItem[];
}

export interface FeedbackComment {
  id: string;
  feedbackItemId: string;
  authorName: string;
  body: string;
  createdUtc: string;
}

export interface BlogPostSummary {
  id: string;
  title: string;
  slug: string;
  tag: string;
  excerpt: string;
  isPublished: boolean;
  publishedAt?: string | null;
  updatedUtc: string;
}

export interface BlogPostDetail extends BlogPostSummary {
  contentMarkdown: string;
}

export interface BlogComment {
  id: string;
  blogPostId: string;
  authorName: string;
  body: string;
  createdUtc: string;
}

export interface AdminUserSummary {
  id: string;
  userName: string;
  name?: string | null;
  email?: string | null;
  roles: string[];
}

export interface MaskedAppConfigItem {
  appId: string;
  key: string;
  maskedValue: string;
  isSecret: boolean;
  updatedUtc: string;
}

export interface OnboardedApp {
  id: string;
  displayName: string;
  description: string;
  category: string;
  icon: string;
  tone: 'mint' | 'sky' | 'violet' | 'amber';
  status: string;
  launchUrl: string;
  settingsRoute?: string | null;
  configKeys?: Record<string, boolean>;
}

export interface AdminOnboardedApp extends OnboardedApp {
  clientId: string;
  backChannelLogoutUri?: string | null;
  redirectUris: string[];
  postLogoutRedirectUris: string[];
  isEnabled: boolean;
  sortOrder: number;
}

export interface UpsertOnboardedAppPayload {
  id: string;
  clientId?: string | null;
  clientSecret?: string | null;
  displayName: string;
  description: string;
  category: string;
  icon: string;
  tone: string;
  status: string;
  launchUrl: string;
  settingsRoute?: string | null;
  backChannelLogoutUri?: string | null;
  redirectUris: string[];
  postLogoutRedirectUris: string[];
  configKeys: Record<string, boolean>;
  isEnabled: boolean;
  sortOrder: number;
}

export interface UserProfile {
  name: string;
  dateOfBirth: string;
  email: string;
  userName: string;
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

  signIn(
    identifier: string,
    password: string,
    returnUrl: string
  ): Observable<{ returnUrl?: string; requiresTwoFactor?: boolean }> {
    return this.getFormToken().pipe(
      switchMap(antiforgery => {
        const body = new URLSearchParams();
        body.set(antiforgery.field, antiforgery.token);
        body.set('username', identifier);
        body.set('password', password);
        body.set('returnUrl', returnUrl);
        return this.http.post<{ returnUrl?: string; requiresTwoFactor?: boolean }>('/login', body.toString(), {
          headers: new HttpHeaders({ 'Content-Type': 'application/x-www-form-urlencoded;charset=UTF-8' })
        });
      })
    );
  }

  signInTwoFactor(code: string, isRecoveryCode: boolean, returnUrl: string): Observable<{ returnUrl: string }> {
    return this.postWithCsrf<{ returnUrl: string }>('/login/2fa', { code, isRecoveryCode, returnUrl });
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

  getSession(): Observable<SessionUser> {
    return this.http.get<SessionUser>('/api/auth/session');
  }

  getApps(): Observable<{ apps: OnboardedApp[] }> {
    return this.http.get<{ apps: OnboardedApp[] }>('/api/apps');
  }

  logout(): Observable<void> {
    return this.getFormToken(true).pipe(
      switchMap(antiforgery =>
        this.http.post<void>('/api/auth/logout', {}, {
          headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token })
        })
      ),
      tap(() => {
        this.cachedToken = null;
      })
    );
  }

  getAppConfig(appId: string): Observable<{ items: MaskedAppConfigItem[] }> {
    return this.http.get<{ items: MaskedAppConfigItem[] }>(`/api/settings/apps/${encodeURIComponent(appId)}`);
  }

  saveAppConfig(appId: string, key: string, value: string): Observable<{ saved: boolean }> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.put<{ saved: boolean }>(
          `/api/settings/apps/${encodeURIComponent(appId)}`,
          { key, value },
          { headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token }) }
        )
      )
    );
  }

  deleteAppConfig(appId: string, key: string): Observable<void> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.delete<void>(`/api/settings/apps/${encodeURIComponent(appId)}/${encodeURIComponent(key)}`, {
          headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token })
        })
      )
    );
  }

  lockSession(): Observable<{ locked: boolean }> {
    return this.postWithCsrf<{ locked: boolean }>('/api/session/lock', {});
  }

  unlockSession(passcode: string): Observable<{ locked: boolean }> {
    return this.postWithCsrf<{ locked: boolean }>('/api/session/unlock', { passcode });
  }

  getSessions(): Observable<{ sessions: UserSessionInfo[] }> {
    return this.http.get<{ sessions: UserSessionInfo[] }>('/api/sessions');
  }

  revokeSession(sessionId: string): Observable<void> {
    return this.postWithCsrf<void>(`/api/sessions/${encodeURIComponent(sessionId)}/revoke`, {});
  }

  revokeOtherSessions(): Observable<{ revoked: number }> {
    return this.postWithCsrf<{ revoked: number }>('/api/sessions/revoke-others', {});
  }

  getTwoFactorInfo(): Observable<TwoFactorSetupInfo> {
    return this.http.get<TwoFactorSetupInfo>('/api/settings/2fa');
  }

  enableTwoFactor(code: string): Observable<{ recoveryCodes: string[] }> {
    return this.postWithCsrf<{ recoveryCodes: string[] }>('/api/settings/2fa/enable', { code });
  }

  disableTwoFactor(code: string): Observable<{ disabled: boolean }> {
    return this.postWithCsrf<{ disabled: boolean }>('/api/settings/2fa/disable', { code });
  }

  setPasscode(passcode: string): Observable<{ saved: boolean }> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.put<{ saved: boolean }>(
          '/api/settings/passcode',
          { passcode },
          { headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token }) }
        )
      )
    );
  }

  getPreferences(): Observable<UserPreferences> {
    return this.http.get<UserPreferences>('/api/settings/preferences');
  }

  savePreferences(prefs: UserPreferences): Observable<{ saved: boolean }> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.put<{ saved: boolean }>('/api/settings/preferences', prefs, {
          headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token })
        })
      )
    );
  }

  getFeedback(appId?: string, status?: string): Observable<{ items: FeedbackItem[]; ownIds?: string[] }> {
    let params = new HttpParams();
    if (appId) params = params.set('appId', appId);
    if (status) params = params.set('status', status);
    return this.http.get<{ items: FeedbackItem[]; ownIds?: string[] }>('/api/feedback', { params });
  }

  deleteFeedback(id: string): Observable<void> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.delete<void>(`/api/feedback/${encodeURIComponent(id)}`, {
          headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token })
        })
      )
    );
  }

  createFeedback(payload: {
    appId: string;
    title: string;
    description: string;
    category: string;
  }): Observable<FeedbackItem> {
    return this.postWithCsrf<FeedbackItem>('/api/feedback', payload);
  }

  toggleFeedbackVote(id: string): Observable<{ voted: boolean }> {
    return this.postWithCsrf<{ voted: boolean }>(`/api/feedback/${encodeURIComponent(id)}/vote`, {});
  }

  getFeedbackComments(id: string): Observable<{ comments: FeedbackComment[] }> {
    return this.http.get<{ comments: FeedbackComment[] }>(`/api/feedback/${encodeURIComponent(id)}/comments`);
  }

  addFeedbackComment(id: string, body: string): Observable<FeedbackComment> {
    return this.postWithCsrf<FeedbackComment>(`/api/feedback/${encodeURIComponent(id)}/comments`, { body });
  }

  updateFeedbackStatus(id: string, status: string, targetRelease?: string | null): Observable<{ updated: boolean }> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.patch<{ updated: boolean }>(
          `/api/feedback/${encodeURIComponent(id)}/status`,
          { status, targetRelease: targetRelease || null },
          { headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token }) }
        )
      )
    );
  }

  getRoadmapTimeline(): Observable<{ phases: RoadmapPhaseView[] }> {
    return this.http.get<{ phases: RoadmapPhaseView[] }>('/api/roadmap');
  }

  upsertRoadmapMilestone(payload: {
    id?: string | null;
    releaseKey?: string | null;
    title: string;
    timeframe: string;
    appId: string;
    summary: string;
    status: string;
    sortOrder: number;
    targetDate?: string | null;
    shippedDate?: string | null;
  }): Observable<RoadmapMilestone> {
    return this.postWithCsrf<RoadmapMilestone>('/api/roadmap/admin/upsert', payload);
  }

  deleteRoadmapMilestone(id: string): Observable<void> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.delete<void>(`/api/roadmap/admin/${encodeURIComponent(id)}`, {
          headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token })
        })
      )
    );
  }

  getPublishedBlogs(search?: string, tag?: string): Observable<{ posts: BlogPostSummary[] }> {
    let params = new HttpParams();
    if (search) params = params.set('search', search);
    if (tag) params = params.set('tag', tag);
    return this.http.get<{ posts: BlogPostSummary[] }>('/api/blog/published', { params });
  }

  getBlogBySlug(slug: string): Observable<BlogPostDetail> {
    return this.http.get<BlogPostDetail>(`/api/blog/published/${encodeURIComponent(slug)}`);
  }

  getBlogComments(slug: string): Observable<{ comments: BlogComment[] }> {
    return this.http.get<{ comments: BlogComment[] }>(`/api/blog/published/${encodeURIComponent(slug)}/comments`);
  }

  addBlogComment(slug: string, body: string): Observable<BlogComment> {
    return this.postWithCsrf<BlogComment>('/api/blog/comments', { slug, body });
  }

  getAdminBlogs(): Observable<{ posts: BlogPostDetail[] }> {
    return this.http.get<{ posts: BlogPostDetail[] }>('/api/blog/admin/all');
  }

  upsertBlogPost(payload: {
    id?: string | null;
    title: string;
    slug: string;
    tag: string;
    excerpt: string;
    contentMarkdown: string;
    isPublished: boolean;
  }): Observable<BlogPostDetail> {
    return this.postWithCsrf<BlogPostDetail>('/api/blog/admin/upsert', payload);
  }

  deleteBlogPost(id: string): Observable<void> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.delete<void>(`/api/blog/admin/${encodeURIComponent(id)}`, {
          headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token })
        })
      )
    );
  }

  bootstrapAdmin(secretKey: string): Observable<{ message: string; roles: string[] }> {
    return this.postWithCsrf<{ message: string; roles: string[] }>('/api/admin/bootstrap', { secretKey });
  }

  promoteAdmin(identifier: string): Observable<{ message: string }> {
    return this.postWithCsrf<{ message: string }>('/api/admin/promote', { identifier });
  }

  demoteAdmin(identifier: string): Observable<{ message: string }> {
    return this.postWithCsrf<{ message: string }>('/api/admin/demote', { identifier });
  }

  getAdminUsers(
    page = 1,
    pageSize = 10,
    search = ''
  ): Observable<{ users: AdminUserSummary[]; totalCount: number; page: number; pageSize: number }> {
    let params = new HttpParams().set('page', String(page)).set('pageSize', String(pageSize));
    if (search.trim()) params = params.set('search', search.trim());
    return this.http.get<{ users: AdminUserSummary[]; totalCount: number; page: number; pageSize: number }>(
      '/api/admin/users',
      { params }
    );
  }

  getAdminApps(): Observable<{ apps: AdminOnboardedApp[] }> {
    return this.http.get<{ apps: AdminOnboardedApp[] }>('/api/admin/apps');
  }

  upsertAdminApp(payload: UpsertOnboardedAppPayload): Observable<AdminOnboardedApp> {
    return this.postWithCsrf<AdminOnboardedApp>('/api/admin/apps/upsert', payload);
  }

  deleteAdminApp(id: string): Observable<void> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.delete<void>(`/api/admin/apps/${encodeURIComponent(id)}`, {
          headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token })
        })
      )
    );
  }

  getProfile(): Observable<UserProfile> {
    return this.http.get<UserProfile>('/api/settings/profile');
  }

  saveProfile(name: string, dateOfBirth: string): Observable<{ saved: boolean }> {
    return this.getFormToken().pipe(
      switchMap(antiforgery =>
        this.http.put<{ saved: boolean }>(
          '/api/settings/profile',
          { name, dateOfBirth: dateOfBirth || null },
          { headers: new HttpHeaders({ 'X-XSRF-TOKEN': antiforgery.token }) }
        )
      )
    );
  }

  changePassword(currentPassword: string, newPassword: string): Observable<{ changed: boolean; otherSessionsRevoked: number }> {
    return this.postWithCsrf<{ changed: boolean; otherSessionsRevoked: number }>('/api/settings/change-password', {
      currentPassword,
      newPassword
    });
  }

  exportAccountData(): Observable<unknown> {
    return this.http.get('/api/settings/export');
  }

  deleteAccount(password: string): Observable<{ deleted: boolean }> {
    return this.postWithCsrf<{ deleted: boolean }>('/api/settings/delete-account', { password });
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

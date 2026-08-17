import { httpResource } from '@angular/common/http';
import { Component, computed, signal } from '@angular/core';
import { FormField, FormRoot, form } from '@angular/forms/signals';
import type { components } from '../../api-types';

export type AuditEventResponse = components['schemas']['AuditEventResponse'];

/** Matches the API's own page size default; the server caps take at 200 regardless. */
const PageSize = 25;

/**
 * Read-only audit trail. There is no audit service: every audit endpoint is a read, and reads go
 * through httpResource() at the call site — a service here would only forward the same URL.
 *
 * Client-scoping is the server's job (a Client Admin's query is narrowed server-side), so the
 * client filter below is a convenience for Operation Admins, not an access control.
 */
@Component({
  selector: 'app-audit-log',
  imports: [FormField, FormRoot],
  templateUrl: './audit-log.component.html',
  styleUrl: './audit-log.component.scss',
})
export class AuditLogComponent {
  readonly filterModel = signal({ clientId: '', action: '' });
  readonly filterForm = form(this.filterModel);

  /** The filters actually in force, separate from the form model so typing doesn't refetch per keystroke. */
  private readonly appliedFilters = signal({ clientId: '', action: '' });
  readonly skip = signal(0);

  applyFilters() {
    this.appliedFilters.set(this.filterModel());
    this.skip.set(0);
  }

  nextPage() {
    this.skip.update((skip) => skip + PageSize);
  }

  previousPage() {
    this.skip.update((skip) => Math.max(0, skip - PageSize));
  }

  private readonly eventsResource = httpResource<AuditEventResponse[]>(() => {
    const { clientId, action } = this.appliedFilters();
    const params: Record<string, string | number> = { skip: this.skip(), take: PageSize };

    if (clientId) {
      params['clientId'] = clientId;
    }

    if (action) {
      params['action'] = action;
    }

    return { url: '/audit', params };
  });

  readonly events = computed(() => this.eventsResource.value() ?? []);
  readonly isLoading = this.eventsResource.isLoading;
  readonly loadError = this.eventsResource.error;

  readonly isFirstPage = computed(() => this.skip() === 0);
  /** A short page means there is nothing after it — the API returns a page, not a total count. */
  readonly isLastPage = computed(() => this.events().length < PageSize);
}

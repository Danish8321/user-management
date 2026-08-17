import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { AuditLogComponent } from './audit-log.component';

describe('AuditLogComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AuditLogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  /** httpResource issues its request asynchronously, so poll until it lands, then flush it. */
  async function flushAudit(urlContains: string, body: unknown[] = []) {
    let pending = httpMock.match((req) => req.urlWithParams.includes(urlContains));
    for (let attempt = 0; pending.length === 0 && attempt < 10; attempt++) {
      await new Promise((resolve) => setTimeout(resolve, 0));
      pending = httpMock.match((req) => req.urlWithParams.includes(urlContains));
    }
    expect(pending.length).toBeGreaterThan(0);
    pending.forEach((req) => req.flush(body));
    await TestBed.inject(ApplicationRef).whenStable();
    return pending;
  }

  const event = {
    id: 'e1',
    actor: 'OperationAdmin:-',
    target: 'group-1',
    action: 'CreateGroup',
    before: null,
    after: '{"name":"team-a"}',
    timestamp: '2026-01-01T00:00:00+00:00',
    clientId: 'acme',
  };

  it('loads the audit trail on init', async () => {
    const fixture = TestBed.createComponent(AuditLogComponent);
    fixture.detectChanges();

    await flushAudit('/audit', [event]);

    expect(fixture.componentInstance.events()).toEqual([event]);
  });

  it('sends only the filters that are set', async () => {
    const fixture = TestBed.createComponent(AuditLogComponent);
    fixture.detectChanges();

    const [request] = await flushAudit('/audit');

    expect(request.request.urlWithParams).not.toContain('clientId');
    expect(request.request.urlWithParams).not.toContain('action');
  });

  it('reloads with the filters when they are applied', async () => {
    const fixture = TestBed.createComponent(AuditLogComponent);
    fixture.detectChanges();
    await flushAudit('/audit');

    fixture.componentInstance.filterModel.set({ clientId: 'acme', action: 'CreateGroup' });
    fixture.componentInstance.applyFilters();

    const [request] = await flushAudit('clientId=acme');

    expect(request.request.urlWithParams).toContain('action=CreateGroup');
    expect(request.request.urlWithParams).toContain('skip=0');
  });

  it('resets paging back to the first page when filters change', async () => {
    const fixture = TestBed.createComponent(AuditLogComponent);
    fixture.detectChanges();
    await flushAudit('/audit');

    fixture.componentInstance.nextPage();
    await flushAudit('skip=25', [event]);
    expect(fixture.componentInstance.skip()).toBe(25);

    fixture.componentInstance.applyFilters();
    await flushAudit('skip=0');

    expect(fixture.componentInstance.skip()).toBe(0);
  });

  it('pages forward and back without going below the first page', async () => {
    const fixture = TestBed.createComponent(AuditLogComponent);
    fixture.detectChanges();
    await flushAudit('/audit');

    fixture.componentInstance.previousPage();
    expect(fixture.componentInstance.skip()).toBe(0);

    fixture.componentInstance.nextPage();
    await flushAudit('skip=25', [event]);

    fixture.componentInstance.previousPage();
    await flushAudit('skip=0');

    expect(fixture.componentInstance.skip()).toBe(0);
  });
});

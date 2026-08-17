import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { AdminAppPermissionsComponent } from './admin-app-permissions.component';
import { CustomRolesService } from './custom-roles.service';

describe('AdminAppPermissionsComponent', () => {
  let fakeCustomRoles: { assignFeatures: ReturnType<typeof vi.fn> };
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    fakeCustomRoles = { assignFeatures: vi.fn(() => of(undefined)) };

    await TestBed.configureTestingModule({
      imports: [AdminAppPermissionsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CustomRolesService, useValue: fakeCustomRoles },
      ],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  async function flushCatalog(body: { clientId: string; permissions: string[] }) {
    let pending = httpMock.match('/admin-app/permissions');
    for (let attempt = 0; pending.length === 0 && attempt < 10; attempt++) {
      await new Promise((resolve) => setTimeout(resolve, 0));
      pending = httpMock.match('/admin-app/permissions');
    }
    pending.forEach((req) => req.flush(body));
    await TestBed.inject(ApplicationRef).whenStable();
  }

  it('loads the admin-app permission catalog', async () => {
    const fixture = TestBed.createComponent(AdminAppPermissionsComponent);
    fixture.componentRef.setInput('roleId', 'role-1');
    fixture.detectChanges();

    await flushCatalog({ clientId: 'user-management-app', permissions: ['manage-groups', 'view-audit-log'] });

    expect(fixture.componentInstance.catalog()).toEqual(['manage-groups', 'view-audit-log']);
  });

  it('assigns the selected permissions to the role via the admin app client id', async () => {
    const fixture = TestBed.createComponent(AdminAppPermissionsComponent);
    fixture.componentRef.setInput('roleId', 'role-1');
    fixture.detectChanges();
    await flushCatalog({ clientId: 'user-management-app', permissions: ['manage-groups'] });

    fixture.componentInstance.selected.set(['manage-groups']);
    fixture.componentInstance.assign();

    expect(fakeCustomRoles.assignFeatures).toHaveBeenCalledWith('role-1', 'user-management-app', {
      features: ['manage-groups'],
    });
  });

  it('surfaces a 403 from the escalation guard as an error', async () => {
    fakeCustomRoles.assignFeatures = vi.fn(() => throwError(() => ({ status: 403 })));
    const fixture = TestBed.createComponent(AdminAppPermissionsComponent);
    fixture.componentRef.setInput('roleId', 'role-1');
    fixture.detectChanges();
    await flushCatalog({ clientId: 'user-management-app', permissions: ['manage-groups'] });

    fixture.componentInstance.assign();

    expect(fixture.componentInstance.assignError()).toBeTruthy();
  });
});

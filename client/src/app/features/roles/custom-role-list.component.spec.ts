import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { CustomRoleListComponent } from './custom-role-list.component';
import { CustomRolesService } from './custom-roles.service';

describe('CustomRoleListComponent', () => {
  let fakeCustomRoles: {
    create: ReturnType<typeof vi.fn>;
    delete: ReturnType<typeof vi.fn>;
  };
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    fakeCustomRoles = {
      create: vi.fn(() => of({ id: 'r2', name: 'auditors', clientId: null })),
      delete: vi.fn(() => of(undefined)),
    };

    await TestBed.configureTestingModule({
      imports: [CustomRoleListComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CustomRolesService, useValue: fakeCustomRoles },
      ],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  async function flushRolesList(body: unknown[] = []) {
    let pending = httpMock.match('/custom-roles');
    for (let attempt = 0; pending.length === 0 && attempt < 10; attempt++) {
      await new Promise((resolve) => setTimeout(resolve, 0));
      pending = httpMock.match('/custom-roles');
    }
    pending.forEach((req) => req.flush(body));
    await TestBed.inject(ApplicationRef).whenStable();
  }

  it('loads and displays custom roles on init', async () => {
    const fixture = TestBed.createComponent(CustomRoleListComponent);
    fixture.detectChanges();

    await flushRolesList([{ id: 'r1', name: 'ops', clientId: null }]);

    expect(fixture.componentInstance.roles()).toEqual([{ id: 'r1', name: 'ops', clientId: null }]);
  });

  it('creates a custom role and reloads the list', async () => {
    const fixture = TestBed.createComponent(CustomRoleListComponent);
    fixture.detectChanges();
    await flushRolesList();

    fixture.componentInstance.createModel.set({ name: 'auditors', global: false });
    fixture.componentInstance.createRole();

    expect(fakeCustomRoles.create).toHaveBeenCalledWith({ name: 'auditors', clientId: null });

    await flushRolesList();
  });

  it('deletes a custom role and reloads the list', async () => {
    const fixture = TestBed.createComponent(CustomRoleListComponent);
    fixture.detectChanges();
    await flushRolesList();

    fixture.componentInstance.deleteRole({ id: 'r1', name: 'ops', clientId: null });

    expect(fakeCustomRoles.delete).toHaveBeenCalledWith('r1');

    await flushRolesList();
  });

  it('hides the Global scope option for Client Admin', async () => {
    const fixture = TestBed.createComponent(CustomRoleListComponent);
    fixture.componentRef.setInput('isClientAdmin', true);
    fixture.detectChanges();
    await flushRolesList();

    expect(fixture.componentInstance.canCreateGlobal()).toBe(false);
  });
});

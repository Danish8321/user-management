import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { GroupListComponent } from './group-list.component';
import { GroupsService } from './groups.service';

describe('GroupListComponent', () => {
  let fakeGroups: {
    create: ReturnType<typeof vi.fn>;
    delete: ReturnType<typeof vi.fn>;
  };
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    fakeGroups = {
      create: vi.fn(() => of({ id: 'g2', name: 'team-b', path: '/global/team-b' })),
      delete: vi.fn(() => of(undefined)),
    };

    await TestBed.configureTestingModule({
      imports: [GroupListComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: GroupsService, useValue: fakeGroups },
      ],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  async function flushGroupsList(body: unknown[] = []) {
    let pending = httpMock.match('/apps/clm-app/groups');
    for (let attempt = 0; pending.length === 0 && attempt < 10; attempt++) {
      await new Promise((resolve) => setTimeout(resolve, 0));
      pending = httpMock.match('/apps/clm-app/groups');
    }
    pending.forEach((req) => req.flush(body));
    await TestBed.inject(ApplicationRef).whenStable();
  }

  it('loads and displays groups for the app on init', async () => {
    const fixture = TestBed.createComponent(GroupListComponent);
    fixture.componentRef.setInput('appClientId', 'clm-app');
    fixture.detectChanges();

    await flushGroupsList([{ id: 'g1', name: 'team-a', path: '/global/team-a' }]);

    expect(fixture.componentInstance.groups()).toEqual([
      { id: 'g1', name: 'team-a', path: '/global/team-a' },
    ]);
  });

  it('creates a group and reloads the list', async () => {
    const fixture = TestBed.createComponent(GroupListComponent);
    fixture.componentRef.setInput('appClientId', 'clm-app');
    fixture.detectChanges();
    await flushGroupsList();

    fixture.componentInstance.createModel.set({ name: 'team-b', global: false });
    fixture.componentInstance.createGroup();

    expect(fakeGroups.create).toHaveBeenCalledWith('clm-app', { name: 'team-b', clientId: null });

    await flushGroupsList();
  });

  it('deletes a group and reloads the list', async () => {
    const fixture = TestBed.createComponent(GroupListComponent);
    fixture.componentRef.setInput('appClientId', 'clm-app');
    fixture.detectChanges();
    await flushGroupsList();

    fixture.componentInstance.deleteGroup({ id: 'g1', name: 'team-a', path: '/global/team-a' });

    expect(fakeGroups.delete).toHaveBeenCalledWith('clm-app', 'g1', '/global/team-a');

    await flushGroupsList();
  });

  it('hides the Global scope option for Client Admin', async () => {
    const fixture = TestBed.createComponent(GroupListComponent);
    fixture.componentRef.setInput('appClientId', 'clm-app');
    fixture.componentRef.setInput('isClientAdmin', true);
    fixture.detectChanges();
    await flushGroupsList();

    expect(fixture.componentInstance.canCreateGlobal()).toBe(false);
  });
});

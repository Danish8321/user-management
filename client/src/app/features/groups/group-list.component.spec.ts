import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { GroupListComponent } from './group-list.component';
import { GroupsService } from './groups.service';

describe('GroupListComponent', () => {
  let fakeGroups: {
    list: ReturnType<typeof vi.fn>;
    create: ReturnType<typeof vi.fn>;
    delete: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    fakeGroups = {
      list: vi.fn(() => of([{ id: 'g1', name: 'team-a', path: '/global/team-a' }])),
      create: vi.fn(() => of({ id: 'g2', name: 'team-b', path: '/global/team-b' })),
      delete: vi.fn(() => of(undefined)),
    };

    await TestBed.configureTestingModule({
      imports: [GroupListComponent],
      providers: [{ provide: GroupsService, useValue: fakeGroups }],
    }).compileComponents();
  });

  it('loads and displays groups for the app on init', () => {
    const fixture = TestBed.createComponent(GroupListComponent);
    fixture.componentRef.setInput('appClientId', 'clm-app');
    fixture.detectChanges();

    expect(fixture.componentInstance.groups()).toEqual([
      { id: 'g1', name: 'team-a', path: '/global/team-a' },
    ]);
  });

  it('creates a group and reloads the list', () => {
    const fixture = TestBed.createComponent(GroupListComponent);
    fixture.componentRef.setInput('appClientId', 'clm-app');
    fixture.detectChanges();

    fixture.componentInstance.newGroupName.set('team-b');
    fixture.componentInstance.createGroup();

    expect(fakeGroups.create).toHaveBeenCalledWith('clm-app', { name: 'team-b', clientId: null });
    expect(fakeGroups.list).toHaveBeenCalledTimes(2);
  });

  it('deletes a group and reloads the list', () => {
    const fixture = TestBed.createComponent(GroupListComponent);
    fixture.componentRef.setInput('appClientId', 'clm-app');
    fixture.detectChanges();

    fixture.componentInstance.deleteGroup({ id: 'g1', name: 'team-a', path: '/global/team-a' });

    expect(fakeGroups.delete).toHaveBeenCalledWith('clm-app', 'g1', '/global/team-a');
    expect(fakeGroups.list).toHaveBeenCalledTimes(2);
  });

  it('hides the Global scope option for Client Admin', () => {
    const fixture = TestBed.createComponent(GroupListComponent);
    fixture.componentRef.setInput('appClientId', 'clm-app');
    fixture.componentRef.setInput('isClientAdmin', true);
    fixture.detectChanges();

    expect(fixture.componentInstance.canCreateGlobal()).toBe(false);
  });
});

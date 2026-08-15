import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { GroupMembersComponent } from './group-members.component';
import { GroupsService } from './groups.service';

describe('GroupMembersComponent', () => {
  let fakeGroups: {
    addMember: ReturnType<typeof vi.fn>;
    removeMember: ReturnType<typeof vi.fn>;
    bulkAddMembers: ReturnType<typeof vi.fn>;
  };
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    fakeGroups = {
      addMember: vi.fn(() => of(undefined)),
      removeMember: vi.fn(() => of(undefined)),
      bulkAddMembers: vi.fn(() => of(undefined)),
    };

    await TestBed.configureTestingModule({
      imports: [GroupMembersComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: GroupsService, useValue: fakeGroups },
      ],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  async function flushMembersList(body: unknown[] = []) {
    let pending = httpMock.match('/apps/clm-app/groups/g1/members');
    for (let attempt = 0; pending.length === 0 && attempt < 10; attempt++) {
      await new Promise((resolve) => setTimeout(resolve, 0));
      pending = httpMock.match('/apps/clm-app/groups/g1/members');
    }
    pending.forEach((req) => req.flush(body));
    await TestBed.inject(ApplicationRef).whenStable();
  }

  function createFixture() {
    const fixture = TestBed.createComponent(GroupMembersComponent);
    fixture.componentRef.setInput('appClientId', 'clm-app');
    fixture.componentRef.setInput('groupId', 'g1');
    fixture.componentRef.setInput('path', '/global/team-a');
    fixture.detectChanges();
    return fixture;
  }

  it('loads and displays members of the group on init', async () => {
    const fixture = createFixture();

    await flushMembersList([{ userId: 'u1', username: 'alice' }]);

    expect(fixture.componentInstance.members()).toEqual([{ userId: 'u1', username: 'alice' }]);
  });

  it('adds a member and reloads the list', async () => {
    const fixture = createFixture();
    await flushMembersList();

    fixture.componentInstance.addMemberModel.set({ userId: 'u2', clientId: 'acme' });
    fixture.componentInstance.addMember();

    expect(fakeGroups.addMember).toHaveBeenCalledWith('clm-app', 'g1', '/global/team-a', {
      userId: 'u2',
      clientId: 'acme',
    });

    await flushMembersList();
  });

  it('removes a member and reloads the list', async () => {
    const fixture = createFixture();
    await flushMembersList();

    fixture.componentInstance.removeMemberClientId.set('acme');
    fixture.componentInstance.removeMember({ userId: 'u1', username: 'alice' });

    expect(fakeGroups.removeMember).toHaveBeenCalledWith(
      'clm-app',
      'g1',
      'u1',
      '/global/team-a',
      'acme',
    );

    await flushMembersList();
  });

  it('bulk-adds members from a comma-separated list and reloads', async () => {
    const fixture = createFixture();
    await flushMembersList();

    fixture.componentInstance.bulkAddModel.set({ userIds: 'u1, u2', clientId: 'acme' });
    fixture.componentInstance.bulkAdd();

    expect(fakeGroups.bulkAddMembers).toHaveBeenCalledWith('clm-app', 'g1', '/global/team-a', [
      { userId: 'u1', clientId: 'acme' },
      { userId: 'u2', clientId: 'acme' },
    ]);

    await flushMembersList();
  });
});

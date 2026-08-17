import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { UserRoleAssignmentComponent } from './user-role-assignment.component';
import { CustomRolesService } from './custom-roles.service';

describe('UserRoleAssignmentComponent', () => {
  let fakeCustomRoles: {
    assignToUser: ReturnType<typeof vi.fn>;
    unassignFromUser: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    fakeCustomRoles = {
      assignToUser: vi.fn(() => of(undefined)),
      unassignFromUser: vi.fn(() => of(undefined)),
    };

    await TestBed.configureTestingModule({
      imports: [UserRoleAssignmentComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CustomRolesService, useValue: fakeCustomRoles },
      ],
    }).compileComponents();
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function createFixture() {
    const fixture = TestBed.createComponent(UserRoleAssignmentComponent);
    fixture.componentRef.setInput('roleId', 'role-1');
    fixture.detectChanges();
    return fixture;
  }

  it('assigns the role to a user', () => {
    const fixture = createFixture();

    fixture.componentInstance.assignModel.set({ userId: 'u1', clientId: 'acme' });
    fixture.componentInstance.assign();

    expect(fakeCustomRoles.assignToUser).toHaveBeenCalledWith('role-1', {
      userId: 'u1',
      clientId: 'acme',
    });
    expect(fixture.componentInstance.assignSucceeded()).toBe(true);
  });

  it('does not submit an incomplete assign form', () => {
    const fixture = createFixture();

    fixture.componentInstance.assignModel.set({ userId: '', clientId: 'acme' });
    fixture.componentInstance.assign();

    expect(fakeCustomRoles.assignToUser).not.toHaveBeenCalled();
  });

  it('surfaces an error when assignment is rejected', () => {
    fakeCustomRoles.assignToUser.mockReturnValue(throwError(() => new Error('403')));
    const fixture = createFixture();

    fixture.componentInstance.assignModel.set({ userId: 'u1', clientId: 'acme' });
    fixture.componentInstance.assign();

    expect(fixture.componentInstance.assignError()).toBe('Could not assign the role.');
  });

  it('unassigns the role from a user', () => {
    const fixture = createFixture();

    fixture.componentInstance.unassignModel.set({ userId: 'u1', clientId: 'acme' });
    fixture.componentInstance.unassign();

    expect(fakeCustomRoles.unassignFromUser).toHaveBeenCalledWith('role-1', 'u1', 'acme');
    expect(fixture.componentInstance.unassignSucceeded()).toBe(true);
  });
});

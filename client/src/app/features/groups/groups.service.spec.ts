import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { GroupsService } from './groups.service';

describe('GroupsService', () => {
  let service: GroupsService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [GroupsService, provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(GroupsService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('creates a group', () => {
    service.create('clm-app', { name: 'team-a', clientId: null }).subscribe();

    const req = httpMock.expectOne('/apps/clm-app/groups');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ name: 'team-a', clientId: null });
    req.flush({ id: 'g1', name: 'team-a', path: '/global/team-a' });
  });

  it('deletes a group', () => {
    service.delete('clm-app', 'g1', '/global/team-a').subscribe();

    const req = httpMock.expectOne('/apps/clm-app/groups/g1?path=/global/team-a');
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('adds a member to a group', () => {
    service.addMember('clm-app', 'g1', '/global/team-a', { userId: 'u1', clientId: 'acme' }).subscribe();

    const req = httpMock.expectOne('/apps/clm-app/groups/g1/members?path=/global/team-a');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ userId: 'u1', clientId: 'acme' });
    req.flush(null);
  });

  it('removes a member from a group', () => {
    service.removeMember('clm-app', 'g1', 'u1', '/global/team-a', 'acme').subscribe();

    const req = httpMock.expectOne(
      '/apps/clm-app/groups/g1/members/u1?path=/global/team-a&userClientId=acme',
    );
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('bulk-adds members to a group', () => {
    const members = [
      { userId: 'u1', clientId: 'acme' },
      { userId: 'u2', clientId: 'acme' },
    ];
    service.bulkAddMembers('clm-app', 'g1', '/global/team-a', members).subscribe();

    const req = httpMock.expectOne('/apps/clm-app/groups/g1/members:bulk?path=/global/team-a');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ members });
    req.flush(null);
  });
});

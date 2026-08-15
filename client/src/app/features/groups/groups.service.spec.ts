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

  it('lists groups for an app', () => {
    let result: unknown;
    service.list('clm-app').subscribe((r) => (result = r));

    const req = httpMock.expectOne('/apps/clm-app/groups');
    expect(req.request.method).toBe('GET');
    req.flush([{ id: 'g1', name: 'team-a', path: '/global/team-a' }]);

    expect(result).toEqual([{ id: 'g1', name: 'team-a', path: '/global/team-a' }]);
  });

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
});

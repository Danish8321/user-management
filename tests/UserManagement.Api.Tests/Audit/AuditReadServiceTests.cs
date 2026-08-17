using UserManagement.Domain.Audit;
using UserManagement.Domain.Groups;

namespace UserManagement.Api.Tests.Audit;

public sealed class AuditReadServiceTests
{
    [Fact]
    public void OperationAdmin_gets_their_requested_query_unchanged()
    {
        var requested = new AuditQuery(ClientId: "acme", Action: "CreateGroup", Target: null, Skip: 0, Take: 50);

        var scoped = AuditReadService.ScopeToActor(BaseRole.OperationAdmin, actingClientId: null, requested);

        Assert.Equal(requested, scoped);
    }

    [Fact]
    public void OperationAdmin_may_query_across_all_clients()
    {
        var requested = new AuditQuery(ClientId: null, Action: null, Target: null, Skip: 0, Take: 50);

        var scoped = AuditReadService.ScopeToActor(BaseRole.OperationAdmin, actingClientId: null, requested);

        Assert.Null(scoped.ClientId);
    }

    [Fact]
    public void ClientAdmin_is_narrowed_to_their_own_client_when_they_ask_for_everything()
    {
        var requested = new AuditQuery(ClientId: null, Action: null, Target: null, Skip: 0, Take: 50);

        var scoped = AuditReadService.ScopeToActor(BaseRole.ClientAdmin, actingClientId: "acme", requested);

        Assert.Equal("acme", scoped.ClientId);
    }

    [Fact]
    public void ClientAdmin_asking_for_another_clients_events_is_narrowed_not_rejected()
    {
        var requested = new AuditQuery(ClientId: "other", Action: null, Target: null, Skip: 0, Take: 50);

        var scoped = AuditReadService.ScopeToActor(BaseRole.ClientAdmin, actingClientId: "acme", requested);

        Assert.Equal("acme", scoped.ClientId);
    }

    [Fact]
    public void ClientAdmin_keeps_their_other_filters_while_being_narrowed()
    {
        var requested = new AuditQuery(ClientId: "other", Action: "DeleteGroup", Target: "g1", Skip: 10, Take: 25);

        var scoped = AuditReadService.ScopeToActor(BaseRole.ClientAdmin, actingClientId: "acme", requested);

        Assert.Equal(new AuditQuery("acme", "DeleteGroup", "g1", 10, 25), scoped);
    }

    [Fact]
    public void Client_base_role_may_never_read_the_audit_trail()
    {
        var requested = new AuditQuery(ClientId: "acme", Action: null, Target: null, Skip: 0, Take: 50);

        Assert.Throws<AuditAccessDeniedException>(
            () => AuditReadService.ScopeToActor(BaseRole.Client, actingClientId: "acme", requested));
    }
}

using SaaSStarter.Web.Features.Tenancy;

namespace SaaSStarter.Tests;

/// <summary>Invitations, roles and switching between organizations.</summary>
public class MembershipTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private async Task<string> InviteAsync(Guid organizationId, string invitedBy, string email, OrgRole role = OrgRole.Member)
    {
        string? token = null;
        var result = await factory.WithServiceAsync<InviteResult, InvitationService>(s =>
            s.InviteAsync(organizationId, invitedBy, email, role, t => { token = t; return "https://localhost/invite/" + t; }));
        Assert.Equal(InviteResult.Sent, result);
        return token!;
    }

    [Fact]
    public async Task An_invited_person_joins_with_the_role_they_were_given()
    {
        var acme = await factory.CreateTenantAsync();
        var email = $"new-{Guid.NewGuid():N}@example.com";
        var token = await InviteAsync(acme.OrganizationId, acme.UserId, email, OrgRole.Admin);
        var userId = await factory.CreateUserAsync(email);

        var accepted = await factory.WithServiceAsync<AcceptResult, InvitationService>(s => s.AcceptAsync(token, userId));

        Assert.Equal(AcceptResult.Accepted, accepted);
        var members = await factory.WithServiceAsync<IReadOnlyList<MemberInfo>, OrganizationService>(s => s.GetMembersAsync(acme.OrganizationId));
        Assert.Contains(members, m => m.UserId == userId && m.Role == OrgRole.Admin);
    }

    [Fact]
    public async Task An_invitation_only_works_for_the_address_it_was_sent_to()
    {
        var acme = await factory.CreateTenantAsync();
        var token = await InviteAsync(acme.OrganizationId, acme.UserId, $"right-{Guid.NewGuid():N}@example.com");
        var someoneElse = await factory.CreateUserAsync($"wrong-{Guid.NewGuid():N}@example.com");

        var result = await factory.WithServiceAsync<AcceptResult, InvitationService>(s => s.AcceptAsync(token, someoneElse));

        Assert.Equal(AcceptResult.EmailMismatch, result);
    }

    [Fact]
    public async Task An_invitation_link_works_once()
    {
        var acme = await factory.CreateTenantAsync();
        var email = $"once-{Guid.NewGuid():N}@example.com";
        var token = await InviteAsync(acme.OrganizationId, acme.UserId, email);
        var userId = await factory.CreateUserAsync(email);

        await factory.WithServiceAsync<AcceptResult, InvitationService>(s => s.AcceptAsync(token, userId));
        var second = await factory.WithServiceAsync<AcceptResult, InvitationService>(s => s.AcceptAsync(token, userId));

        Assert.Equal(AcceptResult.AlreadyAccepted, second);
    }

    [Fact]
    public async Task Nobody_can_switch_into_an_organization_they_dont_belong_to()
    {
        var acme = await factory.CreateTenantAsync();
        var globex = await factory.CreateTenantAsync();

        var switched = await factory.WithServiceAsync<bool, OrganizationService>(s => s.SwitchAsync(acme.UserId, globex.OrganizationId));

        Assert.False(switched);
    }

    [Fact]
    public async Task The_owner_cant_leave_without_handing_over_ownership()
    {
        var acme = await factory.CreateTenantAsync();

        var left = await factory.WithServiceAsync<bool, OrganizationService>(s => s.LeaveAsync(acme.UserId, acme.OrganizationId));

        Assert.False(left);
    }
}

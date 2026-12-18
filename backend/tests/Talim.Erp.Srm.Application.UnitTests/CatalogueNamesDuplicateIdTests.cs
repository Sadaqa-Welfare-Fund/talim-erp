using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The four name maps fold several reference sets into one `Guid` → name dictionary, so an id appearing in two
/// of them would resolve both references to whichever name landed last. The sets are disjoint by construction —
/// one lookup per reference, each against its own table — and these pin that the maps refuse rather than
/// silently pick a winner when they are not.
/// <para>
/// What this guards is a resolver handing the same set in twice, or two lookups overlapping after a refactor:
/// mistakes a developer can make, unlike an actual id collision. Ids come from <c>Guid.NewGuid()</c> — v4, 122
/// random bits — so two rows agreeing is not what last-wins was protecting anyone from. The failure lands where
/// the map is built, naming the duplicated id, instead of in a response that shows one reference under another
/// reference's name.
/// </para>
/// </summary>
public sealed class CatalogueNamesDuplicateIdTests
{
    // The reviewed scenario, made deliberate: a campaign and a partner carrying the same id. Under the indexer
    // the map answered both with "Acme Relief"; the fold now refuses to build at all.
    [Fact]
    public void ProjectNames_TwoReferenceTypesSharingAnId_AreRefused()
    {
        var shared = Guid.NewGuid();

        var ex = Assert.Throws<ArgumentException>(() => ProjectCatalogueNames.From(
            [(Guid.NewGuid(), "Water & Sanitation")],
            [(shared, "Ramadan 2026")],     // campaign
            [(shared, "Acme Relief")]));    // partner, same id

        Assert.Contains(shared.ToString(), ex.Message);
    }

    [Fact]
    public void ProjectNames_DisjointSets_Build()
    {
        var (campaign, partner) = (Guid.NewGuid(), Guid.NewGuid());

        var names = ProjectCatalogueNames.From(
            [(campaign, "Ramadan 2026")],
            [(partner, "Acme Relief")]);

        Assert.Equal("Ramadan 2026", names.NameFor(campaign));
        Assert.Equal("Acme Relief", names.NameFor(partner));
    }

    [Fact]
    public void PartnerNames_TwoCataloguesSharingAnId_AreRefused()
    {
        var shared = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => PartnerCatalogueNames.From(
            [(shared, "Kenya")],        // country
            [(shared, "Swahili")]));    // language
    }

    [Fact]
    public void ContactNames_ACatalogueAndThePartnerLinkSharingAnId_AreRefused()
    {
        var shared = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => ContactCatalogueNames.From(
            [(shared, "Kenya")],            // country
            [(shared, "Acme Relief")]));    // the linked partner
    }

    // The same set handed in twice — the copy-paste this actually protects against, and the reason the guard is
    // on every one of the four rather than only on the map the reviewer read.
    [Fact]
    public void CampaignNames_TheSameSetFoldedTwice_IsRefused()
    {
        var type = new[] { (Guid.NewGuid(), "Emergency Appeal") };

        Assert.Throws<ArgumentException>(() => CampaignCatalogueNames.From(type, type));
    }

    // ── Users fold in on the same terms ───────────────────────────────────────
    // Users arrive through a cross-module seam rather than a repository, which makes them the one reference set
    // the maps do not own the query for. The guard has to cover them too, or a seam returning an id that also
    // names a catalogue row would resolve one under the other's name.

    [Fact]
    public void TaskNames_AUserAndACatalogueSharingAnId_AreRefused()
    {
        var shared = Guid.NewGuid();

        var ex = Assert.Throws<ArgumentException>(() => TaskCatalogueNames.From(
            [(shared, "Call")],          // task type
            [],                          // tags
            [(shared, "Ana Souza")]));   // a user carrying the same id

        Assert.Contains(shared.ToString(), ex.Message);
    }

    [Fact]
    public void ProjectNames_AUserAndAReferenceSharingAnId_AreRefused()
    {
        var shared = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => ProjectCatalogueNames.From(
            [(Guid.NewGuid(), "Water & Sanitation")],
            [],
            [],
            [(shared, "Ana Souza")],        // the manager
            [(shared, "Ramadan 2026")]));   // a campaign carrying the same id
    }

    [Fact]
    public void TaskNames_AUserAndTheCataloguesAreDisjoint_Build()
    {
        var (type, user) = (Guid.NewGuid(), Guid.NewGuid());

        var names = TaskCatalogueNames.From(
            [(type, "Call")],
            [],
            [(user, "Ana Souza")]);

        Assert.Equal("Call", names.NameFor(type));
        Assert.Equal("Ana Souza", names.NameFor(user));
    }

    /// <summary>The fallback the whole read path leans on: an id nobody resolved renders as itself, so a
    /// missing mirror row is visible rather than fatal.</summary>
    [Fact]
    public void TaskNames_AnUnresolvedId_RendersAsItself()
    {
        var ghost = Guid.NewGuid();

        var names = TaskCatalogueNames.From([(Guid.NewGuid(), "Call")]);

        Assert.Equal(ghost.ToString(), names.NameFor(ghost));
    }
}

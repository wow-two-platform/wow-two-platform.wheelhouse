using AwesomeAssertions;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Wheelhouse.Domain.Products.Models;
using Wheelhouse.Domain.Targets.Enums;
using Wheelhouse.Persistence.Repositories;
using Wheelhouse.Tests.Integration.Harness;
using Wheelhouse.Tests.Integration.Support;

namespace Wheelhouse.Tests.Integration.Tests;

/// <summary>
/// The Wheelhouse repositories over a real relational database: slug lookups, listing order, the guards deletes rely on,
/// the JSON columns that hold release sources, ingress and target details, and the API key lookups. Runs on the SDK
/// <see cref="WheelhouseTestDb"/> (Postgres container or in-memory SQLite).
/// </summary>
[Collection(WheelhouseTestDbCollection.Name)]
public sealed class RepositoryTests(WheelhouseTestDb db) : IAsyncLifetime
{
    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        await db.ResetAsync();
        await InventoryRows.SeedWorkspaceAsync(db);
    }

    /// <inheritdoc />
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Products_ShouldListBySlugAndFindOneTracked_WhenStored()
    {
        await using (var ctx = db.NewContext())
        {
            var products = new ProductsRepository(ctx, EntityValidators.Products);
            foreach (var slug in new[] { "zeta", "alpha", "mid" })
                await products.CreateAsync(InventoryRows.Product(slug));
        }

        await using var read = db.NewContext();
        var repository = new ProductsRepository(read, EntityValidators.Products);
        (await repository.GetAllAsync()).Select(product => product.Slug).Should().Equal("alpha", "mid", "zeta");
        var found = await repository.GetBySlugAsync("mid");
        found!.Repository.Should().Be("owner/mid");
        read.Entry(found).State.Should().Be(EntityState.Unchanged);
        (await repository.GetBySlugAsync("missing")).Should().BeNull();
    }

    [Fact]
    public async Task Targets_ShouldListByProductThenAlongThePromotionPath_WhenStored()
    {
        var zeta = InventoryRows.Product("zeta");
        var alpha = InventoryRows.Product("alpha");
        var server = InventoryRows.Server("hel1");
        await using (var ctx = db.NewContext())
        {
            var products = new ProductsRepository(ctx, EntityValidators.Products);
            await products.CreateAsync(zeta);
            await products.CreateAsync(alpha);
            await new ServersRepository(ctx, EntityValidators.Servers).CreateAsync(server);
            var targets = new TargetsRepository(ctx, EntityValidators.Targets);
            // Stored out of order, and with slugs whose alphabet disagrees with the promotion path.
            foreach (var (slug, product, environment) in new[]
            {
                ("zeta-prod", zeta, DeploymentEnvironment.Prod), ("alpha-prod", alpha, DeploymentEnvironment.Prod),
                ("zeta-dev", zeta, DeploymentEnvironment.Dev), ("alpha-dev", alpha, DeploymentEnvironment.Dev),
            })
            {
                var target = InventoryRows.Target(slug, product, server);
                target.Environment = environment;
                await targets.CreateAsync(target);
            }
        }

        await using var read = db.NewContext();
        (await new TargetsRepository(read, EntityValidators.Targets).GetAllAsync()).Select(target => target.Slug).Should()
            .Equal("alpha-dev", "alpha-prod", "zeta-dev", "zeta-prod");
    }

    [Fact]
    public async Task ProductRelease_ShouldRoundTripAsCamelCaseJson_WhenStored()
    {
        var stored = InventoryRows.Product("pilot");
        await using (var ctx = db.NewContext())
            await new ProductsRepository(ctx, EntityValidators.Products).CreateAsync(stored);

        await using var read = db.NewContext();
        var loaded = await new ProductsRepository(read, EntityValidators.Products).GetBySlugAsync("pilot");
        loaded!.Release!.Images.Should().BeEquivalentTo(stored.Release!.Images);
        (loaded.Release.Asset, loaded.Release.Workflow).Should().Be(("pilot-release.tar.gz", "publish.yml"));
        var raw = await read.Database.GetDbConnection()
            .ExecuteScalarAsync<string>("select cast(release as text) from products where slug = 'pilot'");
        raw.Should().Contain("\"asset\"").And.Contain("\"images\"");
    }

    [Fact]
    public async Task ProductComponents_ShouldRoundTripTheFurtherRepositoriesInOrder_AndDefaultToNone_WhenStored()
    {
        var stored = InventoryRows.Product("ocharo") with
        {
            Components =
            [
                new ProductComponentValueObject { Repository = "ocharo-hq/ocharo-studio", Release = InventoryRows.Product("studio").Release },
                new ProductComponentValueObject { Repository = "ocharo-hq/ocharo-assets" },
            ],
        };
        await using (var ctx = db.NewContext())
        {
            var products = new ProductsRepository(ctx, EntityValidators.Products);
            await products.CreateAsync(stored);
            await products.CreateAsync(InventoryRows.Product("single"));
        }

        await using var read = db.NewContext();
        var loaded = await new ProductsRepository(read, EntityValidators.Products).GetBySlugAsync("ocharo");
        loaded!.Components.Select(item => item.Repository).Should().Equal("ocharo-hq/ocharo-studio", "ocharo-hq/ocharo-assets");
        loaded.Components[0].Release!.Images.Should().BeEquivalentTo(stored.Components[0].Release!.Images);
        loaded.Components[1].Release.Should().BeNull();
        (await new ProductsRepository(read, EntityValidators.Products).GetBySlugAsync("single"))!.Components.Should().BeEmpty();
        var raw = await read.Database.GetDbConnection()
            .ExecuteScalarAsync<string>("select cast(components as text) from products where slug = 'ocharo'");
        raw.Should().Contain("\"repository\"").And.Contain("ocharo-hq/ocharo-studio");
    }

    [Fact]
    public async Task ServerIngressAndTargetDetails_ShouldRoundTrip_WhenStored()
    {
        var product = InventoryRows.Product("pilot");
        var server = InventoryRows.Server("hel1");
        var target = InventoryRows.Target("pilot-prod", product, server);
        await using (var ctx = db.NewContext())
        {
            await new ProductsRepository(ctx, EntityValidators.Products).CreateAsync(product);
            await new ServersRepository(ctx, EntityValidators.Servers).CreateAsync(server);
            await new TargetsRepository(ctx, EntityValidators.Targets).CreateAsync(target);
        }

        await using var read = db.NewContext();
        var loadedServer = await new ServersRepository(read, EntityValidators.Servers).GetBySlugAsync("hel1");
        loadedServer!.Ingress.Should().BeEquivalentTo(server.Ingress);
        var loadedTarget = await new TargetsRepository(read, EntityValidators.Targets).GetBySlugAsync("pilot-prod");
        loadedTarget!.Settings.Should().BeEquivalentTo(target.Settings);
        loadedTarget.SmokeChecks.Should().BeEquivalentTo(target.SmokeChecks);
        loadedTarget.Sites.Should().BeEquivalentTo(target.Sites);
    }

    [Fact]
    public async Task SiteAliases_ShouldRoundTripAndRowsWithoutThemReadEmpty_WhenStored()
    {
        var product = InventoryRows.Product("pilot");
        var server = InventoryRows.Server("hel1");
        var target = InventoryRows.Target("pilot-prod", product, server);
        target.Sites =
        [
            new Wheelhouse.Domain.Targets.Models.SiteHostValueObject
            {
                Site = "app", Host = "files.example.com", Aliases = ["files.tenant.example", "files.other.example"],
            },
        ];
        await using (var ctx = db.NewContext())
        {
            await new ProductsRepository(ctx, EntityValidators.Products).CreateAsync(product);
            await new ServersRepository(ctx, EntityValidators.Servers).CreateAsync(server);
            await new TargetsRepository(ctx, EntityValidators.Targets).CreateAsync(target);
            // A row written before aliases existed: the site object has no `aliases` key.
            await ctx.Database.GetDbConnection().ExecuteAsync(
                "update targets set sites = '[{\"site\":\"go\",\"host\":\"go.example.com\"}]' where slug = 'pilot-prod'");
        }

        await using (var read = db.NewContext())
        {
            var old = (await new TargetsRepository(read, EntityValidators.Targets).GetBySlugAsync("pilot-prod"))!;
            old.Sites.Should().ContainSingle().Which.Aliases.Should().NotBeNull().And.BeEmpty();
        }

        await using (var ctx = db.NewContext())
        {
            var targets = new TargetsRepository(ctx, EntityValidators.Targets);
            var loaded = (await targets.GetBySlugAsync("pilot-prod"))!;
            loaded.Sites = target.Sites;
            await targets.UpdateAsync(loaded);
        }

        await using var again = db.NewContext();
        (await new TargetsRepository(again, EntityValidators.Targets).GetBySlugAsync("pilot-prod"))!.Sites.Single().Aliases
            .Should().Equal("files.tenant.example", "files.other.example");
    }

    [Fact]
    public async Task ChangedTargetDetails_ShouldPersist_WhenUpdated()
    {
        var product = InventoryRows.Product("pilot");
        var server = InventoryRows.Server("hel1");
        await using (var ctx = db.NewContext())
        {
            await new ProductsRepository(ctx, EntityValidators.Products).CreateAsync(product);
            await new ServersRepository(ctx, EntityValidators.Servers).CreateAsync(server);
            await new TargetsRepository(ctx, EntityValidators.Targets).CreateAsync(InventoryRows.Target("pilot-prod", product, server));
        }

        await using (var ctx = db.NewContext())
        {
            var targets = new TargetsRepository(ctx, EntityValidators.Targets);
            var target = await targets.GetBySlugAsync("pilot-prod");
            // A replaced list is a change the JSON comparer sees, so the update writes it.
            target!.Sites = [.. target.Sites, new Wheelhouse.Domain.Targets.Models.SiteHostValueObject { Site = "go", Host = "go.example.com" }];
            await targets.UpdateAsync(target);
        }

        await using var read = db.NewContext();
        (await new TargetsRepository(read, EntityValidators.Targets).GetBySlugAsync("pilot-prod"))!.Sites.Select(site => site.Site)
            .Should().Equal("app", "go");
    }

    [Fact]
    public async Task DeleteGuards_ShouldSeeWhatStillRunsOnAProductOrServer_WhenAsked()
    {
        var product = InventoryRows.Product("pilot");
        var idle = InventoryRows.Product("idle");
        var server = InventoryRows.Server("hel1");
        var empty = InventoryRows.Server("fsn1");
        await using (var ctx = db.NewContext())
        {
            var products = new ProductsRepository(ctx, EntityValidators.Products);
            await products.CreateAsync(product);
            await products.CreateAsync(idle);
            var servers = new ServersRepository(ctx, EntityValidators.Servers);
            await servers.CreateAsync(server);
            await servers.CreateAsync(empty);
            await new TargetsRepository(ctx, EntityValidators.Targets).CreateAsync(InventoryRows.Target("pilot-prod", product, server));
            await new VaultsRepository(ctx, EntityValidators.Vaults).CreateAsync(InventoryRows.Vault("hel1-vault", server));
        }

        await using var read = db.NewContext();
        var targets = new TargetsRepository(read, EntityValidators.Targets);
        var vaults = new VaultsRepository(read, EntityValidators.Vaults);
        (await targets.AnyForProductAsync(product.Id), await targets.AnyForProductAsync(idle.Id)).Should().Be((true, false));
        (await targets.AnyForServerAsync(server.Id), await targets.AnyForServerAsync(empty.Id)).Should().Be((true, false));
        (await vaults.AnyForServerAsync(server.Id), await vaults.AnyForServerAsync(empty.Id)).Should().Be((true, false));
    }

    [Fact]
    public async Task LiveKeyLookup_ShouldFindOnlyAnUnrevokedKey_WhenMatchedByHash()
    {
        await using (var ctx = db.NewContext())
        {
            var keys = new IntegrationKeysRepository(ctx, EntityValidators.IntegrationKeys);
            await keys.CreateAsync(InventoryRows.Key("live", "hash-live"));
            await keys.CreateAsync(InventoryRows.Key("revoked", "hash-revoked") with { RevokedAt = DateTimeOffset.UtcNow });
        }

        await using var read = db.NewContext();
        var repository = new IntegrationKeysRepository(read, EntityValidators.IntegrationKeys);
        (await repository.FindLiveByHashAsync("hash-live", CancellationToken.None))!.Name.Should().Be("live");
        (await repository.FindLiveByHashAsync("hash-revoked", CancellationToken.None)).Should().BeNull();
        (await repository.FindLiveByHashAsync("hash-unknown", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task KeyTouch_ShouldWriteOnlyThatKeysLastUse_WhenRecorded()
    {
        var used = InventoryRows.Key("used", "hash-used");
        var idle = InventoryRows.Key("idle", "hash-idle");
        await using (var ctx = db.NewContext())
        {
            var keys = new IntegrationKeysRepository(ctx, EntityValidators.IntegrationKeys);
            await keys.CreateAsync(used);
            await keys.CreateAsync(idle);
        }

        var at = DateTimeOffset.UtcNow;
        await using (var ctx = db.NewContext())
            await new IntegrationKeysRepository(ctx, EntityValidators.IntegrationKeys).TouchAsync(used.Id.ToString(), at, CancellationToken.None);

        await using var read = db.NewContext();
        (await read.IntegrationKeys.FindAsync(used.Id))!.LastUsedAt.Should().BeCloseTo(at, TimeSpan.FromMilliseconds(1));
        (await read.IntegrationKeys.FindAsync(idle.Id))!.LastUsedAt.Should().BeNull();
    }

    [Fact]
    public async Task Keys_ShouldListNewestFirst_WhenCreatedAtDiffers()
    {
        var now = DateTimeOffset.UtcNow;
        await using (var ctx = db.NewContext())
        {
            // Insert out of chronological order to prove the ORDER BY, not insertion order.
            ctx.IntegrationKeys.AddRange(
                InventoryRows.Key("middle", "hash-m", now.AddMinutes(-5)),
                InventoryRows.Key("newest", "hash-n", now),
                InventoryRows.Key("oldest", "hash-o", now.AddMinutes(-10)));
            await ctx.SaveChangesAsync();
        }

        await using var read = db.NewContext();
        (await new IntegrationKeysRepository(read, EntityValidators.IntegrationKeys).GetAllAsync()).Select(key => key.Name)
            .Should().Equal("newest", "middle", "oldest");
    }
}

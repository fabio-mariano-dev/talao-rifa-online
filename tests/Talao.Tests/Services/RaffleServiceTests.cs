using Microsoft.EntityFrameworkCore;
using Talao.Core.Domain;
using Talao.Tests.Support;

namespace Talao.Tests.Services;

public sealed class RaffleServiceTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Create_starts_as_draft_with_one_ticket_per_number()
    {
        var result = await _db.Raffles.CreateAsync(TestDatabase.ValidInput(tickets: 30));

        Assert.True(result.Succeeded, result.Error);
        var raffle = result.Value!;
        Assert.Equal(RaffleStatus.Draft, raffle.Status);
        Assert.Equal("rifa-de-teste", raffle.Slug);
        Assert.Equal("organizador@example.com", raffle.Pix.Key);
        await using var ctx = _db.Factory.CreateDbContext();
        Assert.Equal(30, await ctx.Tickets.CountAsync(t => t.RaffleId == raffle.Id));
    }

    [Fact]
    public async Task Create_generates_unique_slugs()
    {
        var first = await _db.Raffles.CreateAsync(TestDatabase.ValidInput());
        var second = await _db.Raffles.CreateAsync(TestDatabase.ValidInput());

        Assert.Equal("rifa-de-teste", first.Value!.Slug);
        Assert.Equal("rifa-de-teste-2", second.Value!.Slug);
    }

    [Fact]
    public async Task Create_validates_input_and_pix_key()
    {
        var noTitle = TestDatabase.ValidInput();
        noTitle.Title = "";
        var badKey = TestDatabase.ValidInput();
        badKey.PixKeyType = PixKeyType.Cpf;
        badKey.PixKey = "123";
        var badPrice = TestDatabase.ValidInput(price: 10.555m);

        Assert.False((await _db.Raffles.CreateAsync(noTitle)).Succeeded);
        Assert.Equal("CPF inválido.", (await _db.Raffles.CreateAsync(badKey)).Error);
        Assert.False((await _db.Raffles.CreateAsync(badPrice)).Succeeded);
    }

    [Fact]
    public async Task Drafts_are_hidden_from_the_public()
    {
        var draft = (await _db.Raffles.CreateAsync(TestDatabase.ValidInput())).Value!;

        Assert.Null(await _db.Raffles.GetPublicBoardAsync(draft.Slug));
        Assert.Empty(await _db.Raffles.ListAsync(includeDrafts: false));
        Assert.Single(await _db.Raffles.ListAsync(includeDrafts: true));
    }

    [Fact]
    public async Task Update_can_grow_the_raffle()
    {
        var raffle = await _db.CreateOpenRaffleAsync(tickets: 20);
        var input = TestDatabase.ValidInput(tickets: 25);

        var result = await _db.Raffles.UpdateAsync(raffle.Id, input);

        Assert.True(result.Succeeded, result.Error);
        var board = await _db.Raffles.GetBoardAsync(raffle.Id);
        Assert.Equal(25, board!.States.Length);
    }

    [Fact]
    public async Task Update_cannot_drop_reserved_numbers()
    {
        var raffle = await _db.CreateOpenRaffleAsync(tickets: 30);
        await _db.ReserveAsync(raffle.Id, 25);

        var blocked = await _db.Raffles.UpdateAsync(raffle.Id, TestDatabase.ValidInput(tickets: 20));
        var allowed = await _db.Raffles.UpdateAsync(raffle.Id, TestDatabase.ValidInput(tickets: 25));

        Assert.False(blocked.Succeeded);
        Assert.Contains("25", blocked.Error);
        Assert.True(allowed.Succeeded, allowed.Error);
    }

    [Fact]
    public async Task Price_change_does_not_affect_existing_reservations()
    {
        var raffle = await _db.CreateOpenRaffleAsync(price: 10m);
        var reservation = await _db.ReserveAsync(raffle.Id, 1, 2);

        await _db.Raffles.UpdateAsync(raffle.Id, TestDatabase.ValidInput(price: 20m));

        var found = await _db.Reservations.FindByCodeAsync(reservation.Code);
        Assert.Equal(20m, found!.Reservation.Total);
    }

    [Theory]
    [InlineData(RaffleStatus.Draft, RaffleStatus.Closed)]
    [InlineData(RaffleStatus.Draft, RaffleStatus.Drawn)]
    public async Task Invalid_status_changes_are_rejected(RaffleStatus from, RaffleStatus to)
    {
        var raffle = (await _db.Raffles.CreateAsync(TestDatabase.ValidInput())).Value!;
        Assert.Equal(from, raffle.Status);

        Assert.False((await _db.Raffles.ChangeStatusAsync(raffle.Id, to)).Succeeded);
    }

    [Fact]
    public async Task Record_draw_returns_holder_of_the_winning_number()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        var reservation = await _db.ReserveAsync(raffle.Id, 13);

        var outcome = await _db.Raffles.RecordDrawAsync(raffle.Id, 13);

        Assert.True(outcome.Succeeded, outcome.Error);
        Assert.Equal(reservation.Code, outcome.Value!.Holder!.Code);
        var stored = await _db.Raffles.FindAsync(raffle.Id);
        Assert.Equal(RaffleStatus.Drawn, stored!.Status);
        Assert.Equal(13, stored.WinningNumber);
    }

    [Fact]
    public async Task Record_draw_validates_number_and_can_be_undone()
    {
        var raffle = await _db.CreateOpenRaffleAsync(tickets: 50);

        Assert.False((await _db.Raffles.RecordDrawAsync(raffle.Id, 51)).Succeeded);
        var outcome = await _db.Raffles.RecordDrawAsync(raffle.Id, 7);
        Assert.Null(outcome.Value!.Holder);

        Assert.True((await _db.Raffles.ChangeStatusAsync(raffle.Id, RaffleStatus.Closed)).Succeeded);
        var stored = await _db.Raffles.FindAsync(raffle.Id);
        Assert.Null(stored!.WinningNumber);
    }

    [Fact]
    public async Task Delete_is_blocked_while_there_are_reservations()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        var reservation = await _db.ReserveAsync(raffle.Id, 1);

        Assert.False((await _db.Raffles.DeleteAsync(raffle.Id)).Succeeded);

        await _db.Reservations.CancelAsync(reservation.Id);
        Assert.True((await _db.Raffles.DeleteAsync(raffle.Id)).Succeeded);
        Assert.Null(await _db.Raffles.FindAsync(raffle.Id));
    }

    [Fact]
    public async Task Image_upload_checks_type_and_size()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

        Assert.False((await _db.Raffles.SetImageAsync(raffle.Id, png, "image/gif")).Succeeded);
        Assert.False((await _db.Raffles.SetImageAsync(raffle.Id, [1, 2, 3], "image/png")).Succeeded);
        Assert.True((await _db.Raffles.SetImageAsync(raffle.Id, png, "image/png")).Succeeded);

        var image = await _db.Raffles.GetPublicImageAsync(raffle.Slug);
        Assert.Equal("image/png", image!.ContentType);
        Assert.True((await _db.Raffles.FindAsync(raffle.Id))!.HasImage);
    }
}

using Microsoft.EntityFrameworkCore;
using Talao.Core.Domain;
using Talao.Core.Services;
using Talao.Tests.Support;

namespace Talao.Tests.Services;

public sealed class ReservationServiceTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Reserve_holds_numbers_and_snapshots_the_price()
    {
        var raffle = await _db.CreateOpenRaffleAsync(price: 12.5m);

        var result = await _db.Reservations.ReserveAsync(raffle.Id, new ReserveRequest("  Maria   Souza ", "+55 (11) 98765-4321", [7, 3, 7]));

        Assert.True(result.Succeeded, result.Error);
        var reservation = result.Reservation!;
        Assert.Equal([3, 7], reservation.Numbers);
        Assert.Equal("Maria Souza", reservation.BuyerName);
        Assert.Equal("11987654321", reservation.BuyerPhone);
        Assert.Equal(25m, reservation.Total);
        Assert.Equal(6, reservation.Code.Length);

        var board = await _db.Raffles.GetBoardAsync(raffle.Id);
        Assert.Equal(TicketState.Reserved, board!.StateOf(3));
        Assert.Equal(TicketState.Available, board.StateOf(4));
        Assert.Equal(2, board.Summary.Reserved);
        Assert.Equal(25m, board.Summary.AmountPending);
    }

    [Fact]
    public async Task Reserve_is_all_or_nothing_when_a_number_is_taken()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        await _db.ReserveAsync(raffle.Id, 5);

        var result = await _db.Reservations.ReserveAsync(raffle.Id, new ReserveRequest("João Lima", "21987654321", [4, 5, 6]));

        Assert.False(result.Succeeded);
        Assert.Equal([5], result.Unavailable);
        var board = await _db.Raffles.GetBoardAsync(raffle.Id);
        Assert.Equal(TicketState.Available, board!.StateOf(4));
        Assert.Equal(TicketState.Available, board.StateOf(6));
        await using var ctx = _db.Factory.CreateDbContext();
        Assert.Equal(1, await ctx.Reservations.CountAsync());
    }

    [Fact]
    public async Task Concurrent_reservations_of_the_same_number_never_both_succeed()
    {
        var raffle = await _db.CreateOpenRaffleAsync();

        var attempts = Enumerable.Range(0, 8).Select(i =>
            Task.Run(() => _db.Reservations.ReserveAsync(raffle.Id, new ReserveRequest($"Pessoa {i}", "11987654321", [10, 11 + i]))));
        var results = await Task.WhenAll(attempts);

        Assert.Single(results, r => r.Succeeded);
        var board = await _db.Raffles.GetBoardAsync(raffle.Id);
        Assert.Equal(2, board!.Summary.Reserved);
    }

    [Theory]
    [InlineData("Al", "11987654321", "nome")]
    [InlineData("Maria Souza", "12345", "celular")]
    public async Task Reserve_validates_buyer(string name, string phone, string expectedInMessage)
    {
        var raffle = await _db.CreateOpenRaffleAsync();

        var result = await _db.Reservations.ReserveAsync(raffle.Id, new ReserveRequest(name, phone, [1]));

        Assert.False(result.Succeeded);
        Assert.Contains(expectedInMessage, result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task Reserve_rejects_numbers_out_of_range(int number)
    {
        var raffle = await _db.CreateOpenRaffleAsync(tickets: 50);

        var result = await _db.Reservations.ReserveAsync(raffle.Id, new ReserveRequest("Maria Souza", "11987654321", [number]));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Reserve_rejects_empty_selection_and_closed_raffles()
    {
        var raffle = await _db.CreateOpenRaffleAsync();

        var empty = await _db.Reservations.ReserveAsync(raffle.Id, new ReserveRequest("Maria Souza", "11987654321", []));
        await _db.Raffles.ChangeStatusAsync(raffle.Id, RaffleStatus.Closed);
        var closed = await _db.Reservations.ReserveAsync(raffle.Id, new ReserveRequest("Maria Souza", "11987654321", [1]));

        Assert.False(empty.Succeeded);
        Assert.False(closed.Succeeded);
    }

    [Fact]
    public async Task Confirming_and_undoing_payment_moves_amounts()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        var reservation = await _db.ReserveAsync(raffle.Id, 1, 2, 3);

        Assert.True((await _db.Reservations.ConfirmPaymentAsync(reservation.Id)).Succeeded);
        var paid = (await _db.Raffles.GetBoardAsync(raffle.Id))!.Summary;
        Assert.Equal(3, paid.Paid);
        Assert.Equal(30m, paid.AmountPaid);
        Assert.False((await _db.Reservations.ConfirmPaymentAsync(reservation.Id)).Succeeded);

        Assert.True((await _db.Reservations.UndoPaymentAsync(reservation.Id)).Succeeded);
        var undone = (await _db.Raffles.GetBoardAsync(raffle.Id))!.Summary;
        Assert.Equal(0, undone.Paid);
        Assert.Equal(30m, undone.AmountPending);
    }

    [Fact]
    public async Task Cancel_frees_numbers_but_keeps_history()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        var reservation = await _db.ReserveAsync(raffle.Id, 8, 9);

        var result = await _db.Reservations.CancelAsync(reservation.Id);

        Assert.True(result.Succeeded, result.Error);
        var board = await _db.Raffles.GetBoardAsync(raffle.Id);
        Assert.Equal(0, board!.Summary.Sold);
        var list = await _db.Reservations.ListAsync(raffle.Id);
        Assert.Equal(ReservationStatus.Cancelled, Assert.Single(list).Status);
    }

    [Fact]
    public async Task Paid_reservations_cannot_be_cancelled_directly()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        var reservation = await _db.ReserveAsync(raffle.Id, 1);
        await _db.Reservations.ConfirmPaymentAsync(reservation.Id);

        var result = await _db.Reservations.CancelAsync(reservation.Id);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Releasing_the_last_number_cancels_the_reservation()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        var reservation = await _db.ReserveAsync(raffle.Id, 4, 5);

        Assert.True((await _db.Reservations.ReleaseNumberAsync(reservation.Id, 4)).Succeeded);
        var afterFirst = await _db.Reservations.FindByCodeAsync(reservation.Code);
        Assert.Equal([5], afterFirst!.Reservation.Numbers);
        Assert.Equal(ReservationStatus.Pending, afterFirst.Reservation.Status);

        Assert.True((await _db.Reservations.ReleaseNumberAsync(reservation.Id, 5)).Succeeded);
        var afterLast = await _db.Reservations.FindByCodeAsync(reservation.Code);
        Assert.Equal(ReservationStatus.Cancelled, afterLast!.Reservation.Status);
    }

    [Fact]
    public async Task Reservations_are_frozen_after_the_draw()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        var reservation = await _db.ReserveAsync(raffle.Id, 1);
        await _db.Raffles.RecordDrawAsync(raffle.Id, 1);

        Assert.False((await _db.Reservations.ConfirmPaymentAsync(reservation.Id)).Succeeded);
        Assert.False((await _db.Reservations.CancelAsync(reservation.Id)).Succeeded);
    }

    [Fact]
    public async Task Find_by_phone_accepts_any_format_and_ignores_cancelled()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        await _db.ReserveAsync(raffle.Id, 1);
        var cancelled = await _db.ReserveAsync(raffle.Id, 2);
        await _db.Reservations.CancelAsync(cancelled.Id);

        var found = await _db.Reservations.FindByPhoneAsync("+55 11 98765 4321");

        var single = Assert.Single(found);
        Assert.Equal([1], single.Reservation.Numbers);
        Assert.Equal(raffle.Title, single.Raffle.Title);
    }

    [Fact]
    public async Task Find_by_code_is_case_insensitive_and_hides_drafts()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        var reservation = await _db.ReserveAsync(raffle.Id, 1);

        Assert.NotNull(await _db.Reservations.FindByCodeAsync(reservation.Code.ToLowerInvariant()));
        Assert.Null(await _db.Reservations.FindByCodeAsync("XXXXXX"));
        Assert.Null(await _db.Reservations.FindByCodeAsync(null));
    }

    [Fact]
    public async Task Changes_are_published_to_subscribers()
    {
        var raffle = await _db.CreateOpenRaffleAsync();
        var notified = new List<int>();
        _db.Events.Changed += notified.Add;

        await _db.ReserveAsync(raffle.Id, 1);

        Assert.Equal([raffle.Id], notified);
    }
}

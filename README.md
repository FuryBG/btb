# Betty Task

A console slot game with a player wallet: `deposit <amount>`, `withdraw <amount>`, `bet <amount>`, `history`, `exit`.

```
dotnet run --project src/Betty.ConsoleApp
dotnet test
```

## The libraries

```mermaid
graph LR
    ConsoleApp[Betty.ConsoleApp<br/>the host: wiring, commands, casino rules]
    Betting[Betty.Betting<br/>one bet from start to end]
    Wallet[Betty.Wallet<br/>money and the ledger]
    Game[Betty.Game<br/>the slot game]
    Messaging[Betty.Messaging<br/>publish / subscribe]

    ConsoleApp --> Betting
    ConsoleApp --> Wallet
    ConsoleApp --> Game
    ConsoleApp --> Messaging
    Betting --> Wallet
    Betting --> Game
```

The wallet, the game and messaging reference nothing. Betting connects the wallet and the game. The console app is the only place that knows all of them.

Each library is added with one line, and everything in its `Internal` folder is hidden from the host:

```csharp
services.AddMessaging();
services.AddWallet(configuration);
services.AddSlotGame(configuration);
services.AddBetting(configuration);
```

## Betty.Wallet

Keeps the money of the players. Every movement is one entry in an append-only ledger, and the balance is the `BalanceAfter` of the newest entry.

| API | What it does |
|---|---|
| **`IWalletService`** | **for the player** |
| `GetBalanceAsync(walletId)` | the balance; 0 for a wallet that was never used |
| `DepositAsync(walletId, amount, requestId)` | puts money in |
| `WithdrawAsync(walletId, amount, requestId)` | takes money out |
| **`IWalletTransactions`** | **for other services, such as betting** |
| `DebitAsync(walletId, amount, reason, reference, requestId)` | takes money (a stake) |
| `CreditAsync(walletId, amount, reason, reference, requestId)` | pays money the player is owed (a win, a refund). The casino's limits and rules do not apply to it |
| **`ILedger`** | **read only** |
| `GetEntriesAsync(walletId)` | the history of a wallet |

The two sides are separate interfaces on purpose: the side that plays games cannot deposit or withdraw, and the side that serves the player cannot pay out a win.

Every call that moves money carries a `requestId` from the caller, and the same request moves the money once. A request id that was already used for another movement is refused. The `reference` is separate: it says what a movement belongs to, for example a bet id, and the stake and the win of one bet share it.

Answers are a `WalletResult`: success, or one of `NonPositiveAmount`, `TooManyDecimalPlaces`, `AmountTooLarge`, `InsufficientFunds`, `BalanceLimitExceeded`, `RuleViolation`, `RequestConflict`.

| Event (`IWalletEventSink`) | When |
|---|---|
| `FundsCredited(entry)` | a deposit, a win or a refund was written |
| `FundsDebited(entry)` | a withdrawal or a stake was written |

Events go through an outbox: they are delivered at least once, and the ledger entry id tells a receiver it has seen one before.

| Configuration (`Wallet`) | Meaning | Default |
|---|---|---|
| `MaxAmount` | the biggest amount of one deposit, withdrawal or debit | required |
| `MaxBalance` | deposits stop here | required |
| `DecimalPlaces` | 2 for money with cents, 0 for whole tokens or coins | 2 |
| `OutboxRetryInterval` | how often owed events are sent again | 5 seconds |

**Rules.** A casino adds its own rule for deposits and withdrawals by implementing `IWalletRule` and calling `services.AddWalletRule<TRule>()`. A rule gets the wallet, the operation, the amount and the time, and answers allowed or refused.

## Betty.Game

Plays one round of the slot game. It takes a stake and gives back an outcome; it knows nothing about balances.

| API (`IGame`) | What it does |
|---|---|
| `Limits` | the smallest and biggest stake |
| `CheckStake(stake)` | says whether a stake would be accepted, without playing |
| `PlayAsync(stake)` | plays a round and returns the win amount (0 for a loss) |

A stake is rejected with `StakeOutOfRange` or `TooManyDecimalPlaces`. A host can replace the random numbers by registering its own `IRandomSource`.

It publishes no events: a round is reported by betting, as `BetSettled`.

| Configuration (`SlotGame`) | Meaning | Default |
|---|---|---|
| `MinBet`, `MaxBet` | the stake limits, inclusive | required |
| `DecimalPlaces` | must be the same as the wallet's | 2 |
| `PayoutTiers` | the possible results of a spin: `Name`, `Chance`, `MinMultiplier`, `MaxMultiplier` | required |

The chances of all tiers must add up to 1. A tier with `MaxMultiplier` 0 is a losing tier. The shipped tiers are the ones from the task: 50% lose, 40% win up to x2, 10% win between x2 and x10.

## Betty.Betting

Runs one bet: asks the game and the rules, takes the stake, plays the round, pays the win, and refunds the stake if the game fails.

| API (`IBettingService`) | What it does |
|---|---|
| `PlaceBetAsync(walletId, stake, requestId)` | places one bet and returns a `BetResult` with the bet id and the win amount |

The request id is the caller's own id for the call, and the same request id is never played twice: a finished bet gives its first answer again. Betting creates the bet id itself, and every ledger entry of the bet carries it.

A bet is refused with `StakeOutOfRange`, `InvalidStake`, `InsufficientFunds`, `StakeRefused`, `RuleViolation` or `AlreadyPlaced`.

| Event (`IBettingEventSink`) | When |
|---|---|
| `BetPlaced(eventId, betId, walletId, timestamp, stake)` | the stake was taken |
| `BetSettled(eventId, betId, walletId, timestamp, stake, winAmount)` | the bet is final; sent for a loss too, with a win amount of 0 |

Events go through an outbox, like the wallet's. Every event has an id of its own (`eventId`), so a receiver recognises one it has seen before.

| Configuration (`Betting`) | Meaning | Default |
|---|---|---|
| `OutboxRetryInterval` | how often owed events are sent again | 5 seconds |

**Rules.** A casino adds a bet rule by implementing `IBetRule` and calling `services.AddBetRule<TRule>()`. A rule gets the wallet, the stake and the time, and is asked before any money moves. Betting ships no rules of its own.

## Betty.Messaging

A small in-process message bus. It knows nothing about wallets, games or bets.

| API | What it does |
|---|---|
| `IEventPublisher.PublishAsync(event, messageId)` | delivers an event to every handler of its type |
| `IEventHandler<TEvent>` | a subscriber; registered with `services.AddEventHandler<TEvent, THandler>()` |
| `IInbox` | remembers which handler took which message id, so a message that comes twice is handled once |

It has no events and no configuration of its own.

## Betty.ConsoleApp

The host. It wires the libraries together, holds the commands, and owns what is specific to this casino.

| What | Where |
|---|---|
| The commands | `Commands/`: one class per command |
| Events to the bus | `EventBusForwarder` passes the events of the wallet and of betting to the message bus; `EventLogHandler` writes every event to the log |
| The casino's rules | `Rules/`: `StakeLimitRule` is a bet rule, `DailyDepositLimitRule` is a wallet rule |

| Configuration | Meaning | Shipped value |
|---|---|---|
| `Betting:StakeLimit:MaxStake` | the biggest single bet | 10 |
| `Wallet:DailyDepositLimit:MaxDeposit` | the most a player may deposit in one UTC day | 1000000 |

All settings are in `src/Betty.ConsoleApp/appsettings.json` and are checked when the app starts; a wrong value stops the app with a message that lists every problem.

## Architecture and decisions

**The libraries are built as if each were a separate service.** Each one has a small public API, its own configuration and its own storage, and talks to the others only through interfaces. So each can be wrapped in an API and run on its own; today they run in one process because the task is a console app.

**The ledger is the source of truth for money.** The wallet never updates a balance in place. Every movement is a new `LedgerEntry` that is never changed or deleted, and the balance is the `BalanceAfter` of the newest entry. So the balance and the history cannot drift apart, and every amount can be traced to the request or the bet that caused it.

**The stores are not replaceable, on purpose.** A host cannot supply its own ledger store or bet store; both are internal to their library. If it could, the core team would lose control of the most critical part: how money moves, and which writes happen together. The wallet must write a ledger entry and its outbox note in one atomic step. Betting must do the same for a bet and the event that is owed for it. Those guarantees depend on how the store is implemented, so the store stays with the library. I also assume the whole company uses one kind of database (PostgreSQL, SQL Server or another), so there is no need for every casino to bring its own. A database store would be added inside the library, and the host would only choose it in configuration.

**Betting is coupled to the wallet and the game, and that is the next thing to change.** It references both projects, although it only uses their interfaces (`IWalletTransactions`, `IGame`). The next step is to move those interfaces into two contract libraries, `Betty.Wallet.Abstractions` and `Betty.Game.Abstractions`. Betting would then depend on contracts only, and could run with another wallet or another game, or with a client that calls them over the network.

```mermaid
graph LR
    Betting[Betty.Betting]
    WalletAbstractions[Betty.Wallet.Abstractions<br/>IWalletService, IWalletTransactions, ILedger, results, events, rules]
    GameAbstractions[Betty.Game.Abstractions<br/>IGame, results]
    Wallet[Betty.Wallet<br/>the implementation]
    Game[Betty.Game<br/>the implementation]

    Betting --> WalletAbstractions
    Betting --> GameAbstractions
    Wallet --> WalletAbstractions
    Game --> GameAbstractions
```

**The libraries do not know how their events travel.** The wallet and betting each expose a public event sink (`IWalletEventSink`, `IBettingEventSink`). The host implements the sink and decides where the events go: Kafka, RabbitMQ, a log or anything else. `Betty.Messaging` is only a demonstration of publish/subscribe inside one process, and the console app connects the sinks to it.

**The services are singletons because the state is in memory.** The stores are the data, the wallet service holds the wallet locks, and each outbox holds the guard that stops an event from being announced twice at once. With a database those reasons disappear: the data, the lock and the guard all move into the database. The services then hold nothing and become scoped.

**Every library registers itself.** Each has one `ServiceCollectionExtensions` file with an `Add...()` method, so adding a library to a host is one line.

## Patterns used

| Pattern | Where | Example |
|---|---|---|
| **Publish / subscribe** | all of `Betty.Messaging` | A publisher calls `IEventPublisher.PublishAsync`, a subscriber implements `IEventHandler<TEvent>`, and neither knows the other. `EventLogHandler` in the console app subscribes to every event and logs it. |
| **Outbox** | `Betty.Wallet` and `Betty.Betting` | A deposit writes the ledger entry and the note "its event is still owed" in one step (`InMemoryLedgerStore.AppendAsync`). `WalletOutbox` tells the sinks and removes the note only when all of them were told. `WalletOutboxRetry` sends what is left when the host starts and every few seconds. |
| **Inbox** | `Betty.Messaging` | The wallet may send `FundsCredited` twice. The ledger entry id goes along as the message id, and the bus asks `IInbox` whether that handler already took it, so the handler runs once. |
| **Ports and adapters** | the event sinks, `IRandomSource`, the stores | `IWalletEventSink` is a port of the wallet. `EventBusForwarder` in the console app is the adapter: it implements the sink and passes the event to the message bus. A Kafka adapter would implement the same sink. |
| **Idempotency key** | `IWalletService`, `IWalletTransactions`, `IBettingService` | Every call that changes something carries a request id from the caller. The same request moves the money once, and a repeated bet gets its first answer again. |
| **Pessimistic lock** | `WalletService.MoveAsync` | One lock per wallet around read the balance, decide, write. A second call for the same wallet waits and sees the new balance. |
| **Plug-in rules (strategy)** | `IBetRule`, `IWalletRule` | The casino writes `StakeLimitRule` and `DailyDepositLimitRule` and registers each with one line; the libraries do not change. |
| **Repository** | `ILedgerStore`, `IBetStore` | The services save and read through a store interface, with one implementation in memory. |
| **Result type** | `WalletResult`, `PlayResult`, `BetResult` | "Not enough money" is returned as a value, not thrown. Exceptions are kept for real failures and for bugs in the calling code. |

## Known limits

- Everything is stored in memory.
- The wallet's lock works inside one process; with a database it becomes a row lock.
- A bet that is interrupted by a crash stays open, and nothing settles it automatically.
- The result of a round is not stored by the game, so an interrupted bet can only be refunded.
- There is no currency code: one wallet service holds one unit.
- Bet rules are asked before the stake is taken, so a bet rule that reads history would not be exact under two bets at the same moment. Wallet rules are exact, because the wallet asks them while the wallet is locked.

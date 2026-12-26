# Coding

Conventions for code in this repository.

## Test names

Name every test `When<Situation>_Then<Result>`:

- **`When`** is the situation or action being tested.
- **`Then`** is what should be true afterwards.
- Write both parts in PascalCase, with a single underscore before `Then` and no others.

```csharp
[Fact]
public void WhenTheLastMessageIsDeleted_ThenChatTurnsOff()
```

| Instead of | Write |
|---|---|
| `Deleting_the_last_message_turns_chat_off` | `WhenTheLastMessageIsDeleted_ThenChatTurnsOff` |
| `StartsAgainWhenTheValueChanges` | `WhenTheValueChanges_ThenTheTimeStartsAgain` |

Describe the behaviour, not the method being called, so that a failing test's name says what broke. For a `[Theory]`, choose a name that is true for every row of data.

The tests are in `LeagueAutoAccept_Tests`. Run them from the repository root with `dotnet test LeagueAutoAccept_Tests`.

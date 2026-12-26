# Coding

Conventions for code in this repository.

## Test names

Name every test `When_<situation>_Then_<result>`:

- **`When`** is the situation or action being tested.
- **`Then`** is what should be true afterwards.
- Start `When` and `Then` with a capital. Write the rest in lower case with underscores between words, except for names from the code, such as `JsonLog`.

```csharp
[Fact]
public void When_the_last_message_is_deleted_Then_chat_turns_off()
```

| Instead of | Write |
|---|---|
| `Deleting_the_last_message_turns_chat_off` | `When_the_last_message_is_deleted_Then_chat_turns_off` |
| `StartsAgainWhenTheValueChanges` | `When_the_value_changes_Then_the_time_starts_again` |

Describe the behaviour, not the method being called, so that a failing test's name says what broke. For a `[Theory]`, choose a name that is true for every row of data.

The tests are in `LeagueAutoAccept_Tests`. Run them from the repository root with `dotnet test LeagueAutoAccept_Tests`.

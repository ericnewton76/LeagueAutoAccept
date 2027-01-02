using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace LeagueAutoAccept.Screens
{
    /// <summary>What a picker offers, and how to get it.</summary>
    internal sealed class PickerSource<T>
    {
        public required Func<T, string> Name { get; init; }

        /// <summary>Whether Items can be used without calling Load first.</summary>
        public required Func<bool> IsLoaded { get; init; }

        /// <summary>Gets the items from League and returns whether that worked. Runs on a background thread.</summary>
        public required Func<IStatusDisplay, bool> Load { get; init; }

        public required Func<IReadOnlyList<T>> Items { get; init; }

        /// <summary>Translation key of the message shown when Load fails.</summary>
        public required string FailedKey { get; init; }

        /// <summary>Longer names are cut.</summary>
        public int MaximumColumnWidth { get; init; } = 40;
    }

    /// <summary>
    /// A list in columns that typing filters. Hands over the chosen item itself, so what is saved is
    /// always what the pointer was on.
    /// </summary>
    internal sealed class PickerScreen<T> : IScreen
    {
        private const string Pointer = "->";
        private const int PointerWidth = 3;
        private const int MinimumColumnWidth = 20;
        private const int MaximumFilterLength = 100;
        private const string HeartFilter = "Lochel";

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private static readonly string[] Heart =
        {
            "  oooo   oooo",
            " o    o o    o ",
            "o      o      o",
            " o           o",
            "  o         o",
            "   o       o",
            "    o     o",
            "     o   o",
            "      o o",
            "       o"
        };

        private readonly PickerSource<T> source;
        private readonly Action<T> pick;
        private bool isReady;
        private string loadingMessage = "";
        private IReadOnlyList<T> items = Array.Empty<T>();
        private IReadOnlyList<T> shown = Array.Empty<T>();
        private string filter = "";
        private int selected;
        private int firstColumn;
        private int rowsPerColumn = 1;

        /// <param name="pick">Receives the chosen item, on the UI thread.</param>
        public PickerScreen(PickerSource<T> source, Action<T> pick)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.pick = pick ?? throw new ArgumentNullException(nameof(pick));
        }

        public ScreenPosition? Caret { get; private set; }

        /// <summary>Shows the picker right away, and fills it later if the items have to be loaded first.</summary>
        public void Open(ScreenHost host)
        {
            // Keys can arrive before the first draw, which corrects this for any later size
            rowsPerColumn = RowsFor(host.Size);
            host.Push(this);

            if (source.IsLoaded())
            {
                ShowItems();
                return;
            }

            Task.Run(() =>
            {
                bool loaded = false;
                try
                {
                    loaded = source.Load(new LoadingStatus(this, host));
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Loading a list failed.");
                }

                host.Post(() =>
                {
                    if (loaded)
                    {
                        ShowItems();
                    }
                    else
                    {
                        ShowFailure(host);
                    }
                });
            });
        }

        public IRenderable Render(Size size)
        {
            rowsPerColumn = RowsFor(size);
            Caret = null;

            var grid = new TextGrid(size);
            if (isReady == false)
            {
                grid.WriteCentered(grid.CenterRow, loadingMessage, Theme.Notice);
            }
            else
            {
                DrawItems(grid);
            }

            if (filter == HeartFilter)
            {
                for (int i = 0; i < Heart.Length; i++)
                {
                    grid.Write(grid.CenterColumn - 6, grid.CenterRow - 5 + i, Heart[i], Theme.Error);
                }
            }

            string label = Strings.Get("search_label");
            int searchColumn = (size.Width - label.Length - filter.Length) / 2;
            grid.Write(searchColumn, size.Height - 1, label, Theme.Muted);
            grid.Write(searchColumn + label.Length, size.Height - 1, filter, Theme.Value);
            Caret = new ScreenPosition(searchColumn + label.Length + filter.Length, size.Height - 1);
            return grid;
        }

        public void HandleKey(ConsoleKeyInfo key, ScreenHost host)
        {
            switch (key.Key)
            {
                case ConsoleKey.UpArrow:
                    Move(-1);
                    break;
                case ConsoleKey.DownArrow:
                    Move(1);
                    break;
                case ConsoleKey.LeftArrow:
                    Move(-rowsPerColumn);
                    break;
                case ConsoleKey.RightArrow:
                    Move(rowsPerColumn);
                    break;
                case ConsoleKey.Escape:
                    host.Back();
                    break;
                case ConsoleKey.Enter:
                    Choose(host);
                    break;
                case ConsoleKey.Backspace:
                    if (filter.Length > 0)
                    {
                        SetFilter(filter.Substring(0, filter.Length - 1));
                    }
                    break;
                default:
                    // Keys such as F1, Home or Tab don't type anything visible
                    if (char.IsControl(key.KeyChar) == false && filter.Length < MaximumFilterLength)
                    {
                        SetFilter(filter + key.KeyChar);
                    }
                    break;
            }
        }

        // The last row is for the search text, with an empty one above it
        private static int RowsFor(Size size) => Math.Max(1, size.Height - 2);

        private void ShowItems()
        {
            isReady = true;
            items = source.Items();
            SetFilter(filter);
        }

        /// <summary>Replaces the picker, unless the user has left it already.</summary>
        private void ShowFailure(ScreenHost host)
        {
            if (host.Current == this)
            {
                host.Back();
                host.Push(new MessageScreen(() => new[] { Strings.Get(source.FailedKey), Strings.Get("open_league_and_retry") }, MessageBoxButtons.OK, (_, _) => host.Back())
                {
                    TextStyle = Theme.Error
                });
            }
        }

        private void SetFilter(string text)
        {
            filter = text;
            shown = items.Where(item => source.Name(item).Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
            selected = 0;
        }

        private void Move(int offset)
        {
            int target = selected + offset;
            if (target >= 0 && target < shown.Count)
            {
                selected = target;
            }
        }

        private void Choose(ScreenHost host)
        {
            if (isReady == false || filter == HeartFilter)
            {
                return;
            }

            if (shown.Count > 0)
            {
                pick(shown[selected]);
            }
            host.Back();
        }

        private void DrawItems(TextGrid grid)
        {
            int columnWidth = GetColumnWidth(grid.Size.Width);
            int visibleColumns = Math.Max(1, grid.Size.Width / columnWidth);
            int columns = (shown.Count + rowsPerColumn - 1) / rowsPerColumn;

            // Scroll no further than needed to show the selected item, and never past the last column
            int selectedColumn = selected / rowsPerColumn;
            firstColumn = Math.Clamp(firstColumn, Math.Max(0, selectedColumn - visibleColumns + 1), selectedColumn);
            firstColumn = Math.Min(firstColumn, Math.Max(0, columns - visibleColumns));

            int first = firstColumn * rowsPerColumn;
            int end = Math.Min(shown.Count, first + visibleColumns * rowsPerColumn);
            for (int i = first; i < end; i++)
            {
                int column = (i / rowsPerColumn - firstColumn) * columnWidth;
                int row = i % rowsPerColumn;
                if (i == selected)
                {
                    grid.Write(column, row, Pointer, Theme.Pointer);
                }
                grid.Write(column + PointerWidth, row, Fit(source.Name(shown[i]), columnWidth - PointerWidth - 1), Theme.Label(i == selected));
            }

            if (firstColumn > 0)
            {
                grid.Write(0, grid.Size.Height - 1, "<<", Theme.Pointer);
            }
            if (firstColumn + visibleColumns < columns)
            {
                grid.Write(grid.Size.Width - 3, grid.Size.Height - 1, ">>", Theme.Pointer);
            }
        }

        /// <summary>Based on every item rather than the shown ones, so that typing doesn't change the columns.</summary>
        private int GetColumnWidth(int windowWidth)
        {
            int longest = items.Count == 0 ? 0 : items.Max(item => source.Name(item).Length);
            int width = Math.Clamp(longest + PointerWidth + 1, MinimumColumnWidth, source.MaximumColumnWidth);
            return Math.Min(width, Math.Max(MinimumColumnWidth, windowWidth));
        }

        private static string Fit(string name, int width)
        {
            return name.Length <= width ? name : name.Substring(0, width - 1) + "~";
        }

        /// <summary>
        /// Shows progress inside the picker. A message over the whole window would block Escape, and
        /// would stay after leaving the picker.
        /// </summary>
        private sealed class LoadingStatus : IStatusDisplay, IDisposable
        {
            private readonly PickerScreen<T> picker;
            private readonly ScreenHost host;

            public LoadingStatus(PickerScreen<T> picker, ScreenHost host)
            {
                this.picker = picker;
                this.host = host;
            }

            public IDisposable ShowWhile(params string[] lines)
            {
                host.Post(() => picker.loadingMessage = string.Join(' ', lines));
                return this;
            }

            public void Dispose()
            {
                // The next message or the items replace it
            }
        }
    }
}

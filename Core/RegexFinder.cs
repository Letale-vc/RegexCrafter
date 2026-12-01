using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RegexCrafter.Core
{
    /// <summary>
    /// PoE-style pattern line: space separated tokens, quoted tokens may contain spaces.
    ///   "a"   – every such regex must match some line
    ///   "!a"  – no such regex may match any line
    ///   "~a"  – at most one of the ~ regexes may match
    /// Every regex is matched per line, case-insensitive.
    /// </summary>
    public static partial class RegexFinder
    {
        private static readonly Dictionary<string, Regex> Cache = new();

        /// <summary>Optional debug log sink, set by the plugin.</summary>
        public static Action<string> Log { get; set; }

        public static bool ContainsPatternInText(string text, string patternLine)
        {
            ArgumentNullException.ThrowIfNull(text);
            var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            var (exclude, include, single) = ParsePattern(patternLine);

            if (exclude.Length == 0 && include.Length == 0 && single.Length == 0)
            {
                throw new ArgumentException($"Pattern is empty: {patternLine}", nameof(patternLine));
            }

            var excluded = exclude.Where(p => AnyLine(lines, p)).ToArray();
            if (excluded.Length > 0)
            {
                Log?.Invoke($"Excluded by [{string.Join(", ", excluded)}]");
                return false;
            }

            if (single.Count(p => AnyLine(lines, p)) > 1)
            {
                Log?.Invoke($"More than one of [{string.Join(", ", single)}] matched");
                return false;
            }

            var missing = include.Where(p => !AnyLine(lines, p)).ToArray();
            if (missing.Length > 0)
            {
                Log?.Invoke($"Missing [{string.Join(", ", missing)}]");
                return false;
            }

            return true;
        }

        /// <summary>Checks that every regex in a pattern line compiles.</summary>
        public static bool Validate(string patternLine, out string error)
        {
            error = null;
            var (exclude, include, single) = ParsePattern(patternLine);
            foreach (var pattern in exclude.Concat(include).Concat(single))
            {
                try
                {
                    GetRegex(pattern);
                }
                catch (ArgumentException e)
                {
                    error = e.Message;
                    return false;
                }
            }

            return true;
        }

        public static (string[] Exclude, string[] Include, string[] Single) ParsePattern(string patternLine)
        {
            ArgumentNullException.ThrowIfNull(patternLine);
            var exclude = new List<string>();
            var include = new List<string>();
            var single = new List<string>();

            foreach (Match match in TokenRegex().Matches(patternLine))
            {
                var part = match.Value.Trim('"');
                if (part.StartsWith('!'))
                {
                    exclude.Add(part[1..]);
                }
                else if (part.StartsWith('~'))
                {
                    single.Add(part[1..]);
                }
                else if (!string.IsNullOrWhiteSpace(part))
                {
                    include.Add(part);
                }
            }

            return (exclude.ToArray(), include.ToArray(), single.ToArray());
        }

        private static bool AnyLine(string[] lines, string pattern)
        {
            var regex = GetRegex(pattern);
            return lines.Any(regex.IsMatch);
        }

        private static Regex GetRegex(string pattern)
        {
            if (string.IsNullOrEmpty(pattern))
            {
                throw new ArgumentException("Empty regex (a lone \"!\" or \"~\"?)", nameof(pattern));
            }

            lock (Cache)
            {
                if (!Cache.TryGetValue(pattern, out var regex))
                {
                    regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    Cache[pattern] = regex;
                }

                return regex;
            }
        }

        [GeneratedRegex("\".+?\"|[^ ]+")]
        private static partial Regex TokenRegex();
    }
}

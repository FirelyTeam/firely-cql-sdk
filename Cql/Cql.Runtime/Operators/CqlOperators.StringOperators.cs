#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Operators
{
    internal partial class CqlOperators
    {
        #region Combine
        public string? Combine(IEnumerable<string> source, string? separator)
        {
            if (source == null)
                return null;

            // Spec §9.B, Combine: "If the source argument is null, or the source list is empty, the result is
            // null", and "For consistency with aggregate operator behavior, null elements in the input list are
            // ignored." A list holding no non-null element therefore yields null as well, the same as the aggregate
            // operators do for a list they find nothing to aggregate in. Empty strings are elements like any other
            // and keep their separators. The source is walked with a single enumerator so a lazily produced list is
            // not evaluated twice.
            using var elements = source.GetEnumerator();

            StringBuilder? result = null;
            while (elements.MoveNext())
            {
                var element = elements.Current;
                if (element is null)
                    continue;

                if (result is null)
                    result = new StringBuilder(element);
                else
                {
                    result.Append(separator);
                    result.Append(element);
                }
            }
            return result?.ToString();
        }
        #endregion

        #region Concatenate

        public string? Concatenate(string? left, string? right) =>
            (left == null || right == null) ? null : string.Concat(left, right);


        #endregion

        #region EndsWith
        public bool? EndsWith(string argument, string suffix)
        {
            if (argument == null || suffix == null) return null;
            if (suffix.Length == 0) return true;
            if (suffix.Length > argument.Length) return false;

            return argument.Substring(argument.Length - suffix.Length).Equals(suffix);
        }

        #endregion

        #region AtIndex

        public string? Indexer(string? argument, int? index)
        {
            if (argument == null || index == null || index < 0 || index >= argument.Length)
                return null;

            var value = argument[index.Value];
            return value.ToString();
        }

        #endregion

        #region IndexOf

        public int? PositionOf(string? pattern, string? argument)
        {
            if (argument == null || pattern == null)
                return null;

            return argument.IndexOf(pattern);
        }

        #endregion

        #region LastPositionOf

        public int? LastPositionOf(string? argument, string? pattern)
        {
            if (pattern == null || argument == null)
                return null;
            else
                return argument.LastIndexOf(pattern);
        }

        #endregion

        #region Lower
        public string? Lower(string argument)
        {
            if (argument == null)
                return null;
            else
                return argument.ToLower(CultureInfo.InvariantCulture);
        }

        #endregion

        #region Matches
        // §9.B Matches, ReplaceMatches and SplitOnMatches: regular expressions are culture-invariant and use single
        // line mode, so . also matches a line break. A pattern can opt out of single line mode with (?-s).
        private const RegexOptions CqlRegexOptions = RegexOptions.Singleline | RegexOptions.CultureInvariant;

        // §9.B Matches: the pattern uses partial matching, and ^ and $ can be used to match the entire string.
        public bool? Matches(string source, string pattern) =>
            source == null || pattern == null
                ? null
                : Regex.IsMatch(source, pattern, CqlRegexOptions);

        #endregion

        #region ReplaceMatches
        public string? ReplaceMatches(string source, string pattern, string substitution)
        {
            if (source == null || pattern == null || substitution == null)
                return null;
            return Regex.Replace(source, pattern, substitution, CqlRegexOptions);
        }
        #endregion

        #region Split
        public IEnumerable<string>? Split(string stringToSplit, string separator)
        {
            if (stringToSplit == null)
                return null;
            if (separator == null)
                return new[] { stringToSplit };
            // An empty separator splits the string into its characters, as ToChars does (the clarification HL7
            // proposes in FHIR-57841); the empty string has no characters and stays one element.
            if (separator.Length == 0)
                return stringToSplit.Length == 0 ? new[] { stringToSplit } : ToChars(stringToSplit);
            return stringToSplit.Split([separator], StringSplitOptions.None);
        }
        #endregion

        #region ToChars
        public IEnumerable<string>? ToChars(string? argument) =>
            // Logical spec, ToChars: one string for each character, in order; a null argument gives null. A
            // character is a Unicode code point, so a surrogate pair stays one character.
            argument?.EnumerateRunes().Select(rune => rune.ToString()).ToList();
        #endregion

        #region SplitOnMatches
        public IEnumerable<string>? SplitOnMatches(string stringToSplit, string separatorPattern)
        {
            // Spec §9.B, SplitOnMatches: a null stringToSplit gives null, and a string with no match gives a
            // one-element list holding it. A null separatorPattern matches nothing, as a null separator does in Split.
            if (stringToSplit == null)
                return null;
            if (separatorPattern == null)
                return new[] { stringToSplit };

            // Regex.Split would add captured groups to the result, so the parts are cut between matches instead.
            // Empty parts, leading and trailing ones included, are kept, as the CQL reference engine keeps them.
            var parts = new List<string>();
            var start = 0;
            foreach (Match match in Regex.Matches(stringToSplit, separatorPattern, CqlRegexOptions))
            {
                parts.Add(stringToSplit.Substring(start, match.Index - start));
                start = match.Index + match.Length;
            }
            parts.Add(stringToSplit.Substring(start));
            return parts;
        }
        #endregion

        #region StartsWith
        public bool? StartsWith(string argument, string prefix)
        {
            if (argument == null || prefix == null) return null;
            else return argument.StartsWith(prefix);
        }
        #endregion

        #region Substring
        public string? Substring(string source, int? startIndex, int? length = null)
        {
            if (source == null
                || startIndex == null
                || startIndex.Value < 0
                || startIndex.Value >= source.Length)
                return null;
            if (length == null)
            {
                return source.Substring(startIndex.Value);
            }
            else
            {
                if (length.Value <= 0)
                    return string.Empty;
                var subLength = Math.Min(length.Value, source.Length - startIndex.Value);
                return source.Substring(startIndex.Value, subLength);
            }
        }
        #endregion

        #region Upper
        public string? Upper(string argument)
        {
            if (argument == null) return null;
            else return argument.ToUpper(CultureInfo.InvariantCulture);
        }
        #endregion
    }
}

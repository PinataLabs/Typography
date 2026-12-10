---
title: Word and sentence breaking
description: Split a text into words and sentences with the UAX #29 boundary rules, skip the spaces and punctuation between words, and know what the rules do not do.
---

The namespace `PinataLabs.Typography.Unicode` gives you the word and sentence boundaries of
[UAX #29](https://www.unicode.org/reports/tr29/), of the Unicode version that `UnicodeInfo.Version`
gives. You can use them for double-click selection, word counts, search indexing, or to find the
words to hyphenate. They work like [`LineBreakEnumerator`](./line-breaking.md): each enumerator is a
`ref struct` over a `ReadOnlySpan<char>`, it works with `foreach`, and it does not allocate.

## Find the words in a text

`WordBreakEnumerator` returns each stretch of text between two word boundaries. The stretches cover
the text with no gap, so the spaces and punctuation between the words come back as segments of their
own. Each `WordSegment` has three properties:

| Property | Description |
| --- | --- |
| `Start` | The index of the first `char` of the segment. |
| `Length` | The number of `char` values in the segment. |
| `Kind` | A `WordBreakKind`, which says what the segment is. |

`Start` and `Length` count UTF-16 code units, so `Slice(Start, Length)` gives the segment, even when
the text has emoji or other characters outside the Basic Multilingual Plane.

```csharp
using PinataLabs.Typography.Unicode;

string text = "It's 3.5 o'clock, e.g. a_b!";

foreach (WordSegment word in new WordBreakEnumerator(text.AsSpan()))
{
    Console.WriteLine($"[{text.Substring(word.Start, word.Length)}] {word.Kind}");
}
// [It's] Letter
// [ ] None
// [3.5] Number
// [ ] None
// [o'clock] Letter
// [,] None
// [ ] None
// [e.g] Letter
// [.] None
// [ ] None
// [a_b] Letter
// [!] None
```

An empty text gives no segments.

## Skip what is not a word

`WordSegment.Kind` follows the rule status that ICU gives a word boundary. A caller that wants the
words skips the segments of kind `None`:

| `WordBreakKind` | What the segment is |
| --- | --- |
| `Letter` | A word of letters, such as `can't` or `example.com`. |
| `Number` | A number, such as `3,456.789`. |
| `Kana` | A word of katakana. |
| `Ideographic` | One Han character or hiragana, except the iteration marks U+3005 and U+303B, which are letters. |
| `None` | Spaces, punctuation, symbols and line terminators. |

```csharp
static List<string> Words(string text)
{
    List<string> words = [];
    foreach (WordSegment segment in new WordBreakEnumerator(text.AsSpan()))
    {
        if (segment.Kind != WordBreakKind.None)
        {
            words.Add(text.Substring(segment.Start, segment.Length));
        }
    }

    return words;
}

Words("Hello, world 42!"); // ["Hello", "world", "42"]
```

A segment that joins characters of more than one kind, such as `mp3` or `3rd`, has the highest
kind in it, as ICU does: `Ideographic`, then `Kana`, then `Letter`, then `Number`. `mp3` and `3rd`
are both `Letter`.

To select only the words that you can hyphenate or look up in a dictionary, test for
`WordBreakKind.Letter`.

## Know what the rules do not do

The word boundaries of UAX #29 are a default. Four things to know:

- **Chinese, Japanese and Thai have no spaces between words.** UAX #29 puts a boundary on each side
  of every Han character and hiragana, and does not group them into words. The exception is the
  iteration marks U+3005 and U+303B, which are letters under UAX #29 and join the letters beside
  them. Such a character comes
  back as a segment of kind `Ideographic`. A katakana run, which the rules keep together, is one
  `Kana` segment. Splitting Han, hiragana and Thai into words takes a dictionary, which this package
  does not have.
- **A hyphen splits a word.** `out-of-the-box` is four words and three hyphens. Join them yourself
  if you need to. UAX #29 section 4.2 explains why.
- **An apostrophe stays inside a word.** `can't` and `l'objectif` are each one segment. French and
  Italian tailor this, and there is no tailoring parameter here.
- **A combining mark or a joiner stays with the character before it.** `e` and U+0301 are one
  segment, and so are the parts of an emoji ZWJ sequence or a flag.

## Find the sentences in a text

`SentenceBreakEnumerator` gives each sentence as a `SentenceSegment` with `Start` and `Length`, in
the same units. A sentence includes the closing punctuation, the spaces and the line terminator that
follow its end, so the segments cover the text with no gap:

```csharp
string text = "Dr. smith arrived. He said \"Hello.\" Then left! Was it 3.5? Yes.";

foreach (SentenceSegment sentence in new SentenceBreakEnumerator(text.AsSpan()))
{
    Console.WriteLine($"[{text.Substring(sentence.Start, sentence.Length)}]");
}
// [Dr. smith arrived. ]
// [He said "Hello." ]
// [Then left! ]
// [Was it 3.5? ]
// [Yes.]
```

The rules do not know abbreviations. A full stop is not a sentence end when a lowercase letter
follows it, so `Dr. smith` stays together. When a capital letter follows, as in `Mr. Smith`, the
text breaks after `Mr.`. UAX #29 leaves this to tailoring, such as the sentence break suppressions
of CLDR, and this package does not tailor.

A paragraph separator, such as a line feed or U+2029, always ends a sentence, and it belongs to the
sentence it ends.

## Check the rules against the Unicode tests

`WordBreakTest.txt` and `SentenceBreakTest.txt` of the Unicode version of the data pass in full. They
are in `tests/UnicodeTestData` in the repository.

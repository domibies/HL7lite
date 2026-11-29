# Changelog

## [Unreleased]

### Fixed
- Escape sequences: a field ending in the escape character no longer fails; `\Xhh..\` decodes one character per byte; invalid hex, formatting commands (`\.sp\`) and locally defined sequences (`\Z..\`) are kept verbatim instead of losing their escape characters.
- Parsed content serializes exactly as received, so messages with non-standard escape sequences now parse and round-trip.
- Timestamps written by the library always use the Gregorian calendar, regardless of the current culture.
- `MessageHelper.ParseDateTime` returns the correct offset for negative time zones with minutes (`-0530` is -05:30, was -04:30).
- Messages with more than 32,767 segments parse. `SegmentCount` is capped at 32,767.
- A segment added after a removal is always placed last.
- `MessageHelper.ExtractMessages` runs in linear time.
- A leading byte order mark is ignored when parsing.
- `new Field().Value`, `new Message().GetHashCode()` and `ParseDateTime(null)` no longer throw `NullReferenceException` / `ArgumentNullException`.

### Security
- `GetNACK` encodes the acknowledgement code and error text, so they cannot add fields or segments.
- `AddSegmentMSH` rejects values containing the field separator or a line break.
- Field, repetition, component and subcomponent positions that create elements are limited to 10,000; larger or non-numeric positions throw `HL7Exception` instead of allocating or throwing `ArgumentOutOfRangeException`.
- Validation errors no longer include segment content; they report the segment number instead.

### Added
- `HL7Exception(string message, string code, Exception innerException)`. Wrapped failures now carry the original exception as `InnerException`.

### Changed
- Target frameworks are now `netstandard2.0` and `net462`. The `netstandard1.3` and `netstandard1.6` targets are dropped; .NET Framework 4.6.1 and later keep working, .NET Framework 4.6 and .NET Core 1.x are no longer supported.
- The package now ships SourceLink information and a symbol package.

## [2.0.0-rc.1] - 2025-07-23

### Added
- **Complete Fluent API** - Modern, intuitive API for HL7 message manipulation
  - Safe-by-default encoding: `Set()` automatically encodes HL7 delimiters
  - Clear data separation: `Raw` property for HL7 data, `ToString()` for display
  - `SetRaw()` methods with hierarchical delimiter validation
  - Pure navigation pattern for clear, readable code
  - Complete abstraction with `FluentMessage.Create()`
  - Field repetitions with fluent `AddRepetition()` methods
  - LINQ-compatible collections for segments and repetitions
  - Path-based access with encoding support
  - Segment groups for analyzing message structure
  - MSHBuilder for creating MSH segments
  - DateTime utilities for HL7 date/time formats
  - Deep copy functionality
  - Safe parsing with `TryParse()` result pattern

### Changed
- Fluent API uses safe-by-default encoding (Set methods encode delimiters)
- Clear separation between Raw (HL7 data) and ToString() (human display)
- All fluent API methods use consistent Set() naming

### Fixed
- Segment.DeepCopy() now preserves field content for fluent-created segments
- Component/SubComponent mutations properly update parent field values
- Field repetitions correctly target specific segment instances

### Metrics
- 924 tests (up from 55 in v1.2.0)
- almost 90% line coverage, and 85% branch coverage
- 40 source files with 7,369 lines of code
- 54 commits implementing the fluent API
- Zero breaking changes to existing API
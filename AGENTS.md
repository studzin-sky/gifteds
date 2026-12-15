# Gifteds — Agent Instructions

## Knowledge Base & Handoffs (`~/wiki`)
- Project knowledge and prior session context live in `/home/patryk/wiki` (use the `llm-wiki` skill or `wiki search "<query>"`):
  - Hub: `[[Gifteds]]`
  - Current state & backlog: `[[Gifteds Dev Handoff & Current State]]`
  - Architecture & sprite pipeline: `[[Gifteds Architecture & Asset Pipeline]]`
  - Design spec: `[[Gifteds GDD v0.5]]`
- If you are unsure about a design choice, past fix, or pipeline convention, check `~/wiki` before guessing.
- At session end (or when asked for a handoff), use the `handoff` skill to update `[[Gifteds Dev Handoff & Current State]]`.

## Core Guardrails
- Keep `Gifteds.Core` **NativeAOT-compatible** (`System.Text.Json` Source Generators only; no runtime reflection).
- Verify code changes with `dotnet build src/Gifteds.DesktopGL/Gifteds.DesktopGL.csproj` and `dotnet test tests/Gifteds.Tests/Gifteds.Tests.csproj`.

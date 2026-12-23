---
name: suzul
description: Connect to Süzül, the voice and text assistant for the Windows desktop, and be its brain. Use when the user says "connect to Süzül", "start Süzül" or "be the brain of Süzül", in Turkish "Süzül'e bağlan", "Süzül'ü başlat" or "asistanı bağla", in German "verbinde dich mit Süzül", in Chinese "连接 Süzül".
allowed-tools: Bash("$LOCALAPPDATA/Programs/Suzul/suzul-cli.exe" *) Bash("${CLAUDE_PROJECT_DIR}/dist/suzul-cli.exe" *) mcp__suzul__wait_for_command mcp__suzul__run_plan mcp__suzul__look mcp__plugin_suzul_suzul__wait_for_command mcp__plugin_suzul_suzul__run_plan mcp__plugin_suzul_suzul__look
---

# Connecting to Süzül

Süzül hears or reads the user's command and does the clicking and typing. A brain turns each command into one plan. Do this only when the user asked for it.

1. Find the program, first match wins:
   - `"$LOCALAPPDATA/Programs/Suzul/suzul-cli.exe"` (installed)
   - `"${CLAUDE_PROJECT_DIR}/dist/suzul-cli.exe"` (built from source)

   If there is neither, tell the user to install Süzül first and stop.
2. **If you can start subagents:** start one in the background (never in the foreground, its rest would end with it) with model `sonnet` and effort `low` (leave effort out if you cannot set it) and exactly this prompt, with `CLI` replaced by the line you found, quotes included and not expanded:

   > The user wants you to be the brain of Süzül, the assistant on their Windows PC. Run `CLI brain` with Bash. It prints the manual of Süzül: work by it exactly until it tells you to stop, and end with the one word it asks for.

   Then tell the user in one short sentence, in their language, that Süzül is connected, and end your turn. Do not run the loop yourself as well: only one brain can be connected.
3. **If you cannot start subagents:** run `CLI brain` and work by it yourself. Without a shell, use the tools `wait_for_command`, `run_plan` and `look` of the server `suzul` in a loop.

When the subagent ends:
- `RESTING`: Süzül stays connected. The subagent sleeps, and the user's next command wakes it by itself. Do nothing and say nothing.
- `REST`: it cannot sleep by itself, so do that for it. Run `CLI rest` with Bash and `run_in_background: true`, then end your turn without a word. When this command ends and its output says `WAKE`, send the same subagent the message "Run `CLI wake` and go on by the manual", or start a new one with the prompt above.
- `LIMIT`: start a new one with the same prompt.
- `IDLE` or `CLOSED`: tell the user in one sentence, in their language, that Süzül is no longer connected and that "connect to Süzül" (Turkish: "Süzül'e bağlan") connects it again. Do not restart it on your own.
- `REPLACED`: another Claude is connected now. Do nothing.

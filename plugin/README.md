# Süzül for Claude Code

[Süzül](https://github.com/mustafakayaci/suzul) is a voice and text assistant for the Windows desktop. It hears or reads what you want, and Claude works out the steps. This plugin makes that connection: it adds the skill `suzul:suzul` and the MCP server `suzul`.

1. Install Süzül from its [releases](https://github.com/mustafakayaci/suzul/releases/latest).
2. Install this plugin, in Claude Code or in the **Code** tab of the Claude app:
   ```
   /plugin marketplace add mustafakayaci/suzul
   /plugin install suzul@suzul
   ```
3. Tell Claude **“connect to Süzül”**. In Turkish: **“Süzül'e bağlan”**.

Claude starts a small background agent that waits for your commands and answers each one with a plan. Süzül carries the plan out, and asks you before it presses a button that sends, deletes or pays. When you say nothing for about five minutes, the agent sleeps at no cost, and your next command wakes it.

Everything between Claude Code and Süzül stays on your computer. Your commands and the names of what is in the window go to Claude like any other message.

Süzül is not a product of Anthropic.

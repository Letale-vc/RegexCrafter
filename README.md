# RegexCrafter

**Installation:**

* Place this plugin in the ```/Plugins/Source/``` directory for ExileAPI.

Where take map regex : <https://poe.re/#/maps>

**Development:**

* `Core/` – pure crafting logic (regex matching, recipes, decisions), no ExileCore dependency.
* `Game/`, `Places/` – reading the game and sending input.
* `Crafting/` – craft loop and recipe editor UI.
* Tests cover `Core/`: `dotnet test Tests`

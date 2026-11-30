# Layout edits are commands

Every change to a layout (add a wall, move a node, cut an opening, place an object) is a command object applied through Core, rather than a direct field edit. Undo and redo replay the command history, and the same commands are what a future multiplayer layer would send between peers. The prototype instead copied the whole layout before each edit; that was simpler but cannot be synced and costs memory in proportion to layout size.

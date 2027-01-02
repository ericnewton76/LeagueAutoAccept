# LeagueAutoAccept docs

- [MainLogic workflow](main-logic-workflow.md): how the app accepts the queue, picks, bans and sends chat messages
- [Coding](coding.md): conventions for code and tests
- [Building a release](releasing.md): how to version, build, check and publish the exe

## Viewing these docs

This folder is a [docsify](https://docsify.js.org) site. Docsify renders the Markdown files in the browser, so there is no build step.

You need [Node.js](https://nodejs.org) for the local preview and an internet connection, because docsify and Mermaid load from a CDN. From the `docs` folder:

```
npm install
npm start
```

Then open <http://localhost:3000>. The page reloads when you save a file. Press Ctrl+C to stop the server.

`npm run open` does the same as `npm start` and also opens your browser. Opening `index.html` directly from disk does not work.

## Editing these docs

| To do this | Change this |
|---|---|
| Edit the home page | `README.md` |
| Add a page | Create a `.md` file here, then link it from `_sidebar.md` |
| Change the menu | `_sidebar.md` |
| Change the site name, theme or plugins | `index.html` ([options](https://docsify.js.org/#/configuration)) |

For a diagram, use a fenced code block with the language `mermaid`:

````markdown
```mermaid
flowchart LR
    A["Queue pops"] --> B["Accept"]
```
````

## Publishing

The folder can be hosted as it is on any static web host. For GitHub Pages, choose "Deploy from a branch" in the repository's Pages settings and select the `/docs` folder.

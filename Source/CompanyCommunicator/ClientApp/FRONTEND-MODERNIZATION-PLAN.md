# Frontend modernization plan — Company Communicator ClientApp

## Why this is a separate, documentation-only deliverable

This environment's antivirus blocks the official npm registry (`registry.npmjs.org`)
at the TLS layer — the same way it blocked `api.nuget.org` (see
`Deployment/bicep/README.md` and the nuget.config change for that precedent). Unlike
NuGet, there is **no safe, officially-sanctioned npm registry mirror** available here:
`registry.npmmirror.com` and `registry.yarnpkg.com` are also blocked, and the only
reachable alternatives (`r.cnpmjs.org`, Tencent Cloud mirrors) are unofficial
third-party services that should not be used for a Microsoft-affiliated repository's
supply chain without explicit approval.

Because of this, **no `npm install`, `npm run build`, or `npm test` could be executed
or verified** in this environment. Making speculative, unverified changes to the
bundler/framework stack (Create React App → Vite, React 16 → 18) risked leaving the
frontend in a broken, half-migrated state with no way to detect or fix it before the
user could intervene. Instead, this document captures the **exact, actionable plan**
to execute once normal npm registry access is available (a different machine/network,
or once IT allowlists `registry.npmjs.org` the same way `api.nuget.org` was requested
to be allowlisted for NuGet).

## Current state (confirmed facts)

- `react` / `react-dom`: **16.8.6** (React 16 is long past end-of-life; latest is React 19,
  but React 18 is the safer, less disruptive target given this codebase's patterns).
- `react-scripts`: **^4.0.3** (Create React App). **CRA is officially deprecated** —
  Meta archived the `create-react-app` repository in Feb 2025 and no longer recommends
  it for new or existing projects.
- `typescript`: **3.5.1** — extremely old (released 2019); incompatible with modern
  `@types/react` 18 typings in several places and blocks most other upgrades.
- `tslint` / `tslint-microsoft-contrib`: **TSLint was deprecated and archived by
  Palantir in 2019** in favor of ESLint + `typescript-eslint`. The Azure DevOps
  pipeline's `TSLint@1` task was already removed in this same pass (see
  `azure-pipelines.yml`) because it has no replacement input to lint if the project
  stops using TSLint.
- 3 class components use the **non-`UNSAFE_`-prefixed deprecated lifecycle method**
  `componentWillReceiveProps` (not a hard blocker — it still runs under React 18, but
  logs a deprecation warning and will eventually need to move to `componentDidUpdate`):
  `components/Messages/messages.tsx`, `components/ScheduledMessages/ScheduledMessages.tsx`,
  `components/DraftMessages/draftMessages.tsx`.
- `src/index.tsx` calls the **legacy `ReactDOM.render(...)` API**, which still works
  under React 18 but prints a deprecation warning and opts out of React 18's
  concurrent rendering features. React 18's replacement is
  `ReactDOM.createRoot(...).render(...)`.
- `components/TabContainer/tabContainer.tsx` reads `process.env.REACT_APP_HEADERIMAGE`
  / `process.env.REACT_APP_HEADERTEXT` — these are **webpack/CRA-specific** environment
  variable injections. The already-updated `Deployment/bicep/main.bicep` (and the two
  ARM JSON mirrors) still set these as `REACT_APP_HEADERTEXT`/`REACT_APP_HEADERIMAGE`
  App Service settings for the Kudu build step. **If the bundler is ever switched away
  from CRA/webpack (e.g. to Vite), this environment variable contract must be migrated
  in lockstep** (Vite requires a `VITE_` prefix and `import.meta.env.VITE_*` instead of
  `process.env.REACT_APP_*`), and the infra templates must be updated to match at the
  same time, or the header text/logo customization feature will silently stop working.

## Recommended approach: two-phase upgrade, not one big-bang rewrite

### Phase A — Low-risk dependency/API bumps (do this first, can be done at any time
once npm access is available, independent of Phase B)

1. `npm install react@18 react-dom@18`
2. `npm install -D @types/react@18 @types/react-dom@18`
3. Update `src/index.tsx` to use the React 18 root API:
   ```tsx
   import { createRoot } from 'react-dom/client';
   // ...
   const container = document.getElementById('root')!;
   const root = createRoot(container);
   root.render(
       <Provider store={store}>
           <App />
       </Provider>
   );
   ```
4. Replace `componentWillReceiveProps(nextProps)` with `componentDidUpdate(prevProps)`
   in the 3 files listed above (the equivalent logic is: compare `this.props` against
   `prevProps` instead of comparing `nextProps` against `this.props`; the state update
   that used to happen synchronously *before* the re-render now happens in
   `componentDidUpdate`, which runs *after* — if the component calls `this.setState`
   inside, React automatically batches it before the next paint, so behavior is
   preserved, but each of these 3 call sites needs individual review since the exact
   change depends on what each one does with `nextProps`).
5. Run `npm run build` and `npm test` locally; fix any TypeScript/compile errors that
   surface (expect a handful from stricter React 18 types, e.g. implicit-children
   typing changes).
6. Bump `typescript` to a modern 5.x release (needed for React 18 types to resolve
   cleanly) and update `@types/node`, `@types/jest` accordingly. `react-scripts@4` has
   known friction with TypeScript 5.x (an older pinned `fork-ts-checker-webpack-plugin`
   version) — test this bump carefully; if it fails, this is the strongest signal that
   Phase B (dropping CRA) should happen first.

### Phase B — Replace Create React App with Vite (bigger, do this deliberately with
a working build-and-test loop available, not blind)

1. `npm install -D vite @vitejs/plugin-react vite-tsconfig-paths`
2. Remove `react-scripts` and its CRA-specific devDependencies.
3. Move `public/index.html` to the project root as `index.html`, add a
   `<script type="module" src="/src/index.tsx"></script>` tag, remove the
   `%PUBLIC_URL%` placeholders (Vite serves everything relative to the root).
4. Add `vite.config.ts` with the React plugin and (if the app relies on absolute
   `src/...` imports) the tsconfig-paths plugin.
5. Replace every `process.env.REACT_APP_*` reference with `import.meta.env.VITE_*`
   (only one known call site: `tabContainer.tsx`'s two reads of
   `REACT_APP_HEADERIMAGE`/`REACT_APP_HEADERTEXT` — but do a final
   `grep -r "process.env.REACT_APP" src/` pass before considering this done).
6. **Update the infrastructure in lockstep**: in `Deployment/bicep/main.bicep` (and its
   two ARM JSON mirrors, `Deployment/azuredeploy.json` /
   `Deployment/azuredeploy.sandbox-test.json`), rename the Web App's
   `REACT_APP_HEADERTEXT`/`REACT_APP_HEADERIMAGE` app settings to
   `VITE_HEADERTEXT`/`VITE_HEADERIMAGE` to match. Also update
   `WEBSITE_NODE_DEFAULT_VERSION` if Vite requires a newer Node baseline than the `~20`
   already configured (it doesn't, Node 20 is sufficient).
7. Update `npm run build`/`start`/`test` scripts to Vite's equivalents (`vite build`,
   `vite`, and a Vitest-based `test` script — CRA's `react-scripts test` is a Jest
   wrapper; Vite projects conventionally use Vitest instead of Jest, which requires
   moving any Jest-specific config/mocks).
8. Replace `tslint`/`tslint-microsoft-contrib` with `eslint` + `typescript-eslint` +
   `eslint-plugin-react`; add an `.eslintrc.cjs` and an `npm run lint` script. Once this
   exists, add a lint step back to `azure-pipelines.yml` and
   `.github/workflows/build-and-test.yml`.
9. Full regression pass: `npm run build`, `npm run lint`, `npm test`, then manually
   load the compose/send/preview UI in a browser against a real backend to confirm no
   runtime regressions (routing, i18n, adaptive card rendering, and the Fluent UI
   Northstar/Office UI Fabric component libraries in particular are worth watching,
   since both are themselves old/semi-deprecated UI kits — consider whether to also
   migrate to `@fluentui/react-components` v9 as a true, separate follow-up; that is
   explicitly out of scope for this plan).

## Update (2026-11-30): confirmed build-breaking issue, not just a warning

Pushing this migrated code to GitHub Actions (`windows-latest`, Node.js 22 preinstalled on
the runner) surfaced a **hard build failure**, not just a deprecation warning:

```
Error: error:0308010C:digital envelope routines::unsupported
    at Object.createHash (node:crypto:139:10)
    ... at webpack/lib/util/createHash.js:135:53
Node.js v22.23.5
```

Root cause: `react-scripts@4` bundles **Webpack 4**, which calls `crypto.createHash` with a
legacy hashing algorithm. Node.js 17+ ships **OpenSSL 3**, which rejects that call
(`ERR_OSSL_EVP_UNSUPPORTED`) unless the legacy provider is explicitly re-enabled. This is a
well-known, widely-documented CRA/Webpack 4 + modern Node.js incompatibility.

**Stopgap fix applied** (not a long-term solution, just unblocks CI/local builds today):
`NODE_OPTIONS=--openssl-legacy-provider` is now set around every `npm install`/`npm run
build` invocation — see `PublishRunWebpack` in
`Microsoft.Teams.Apps.CompanyCommunicator.csproj` and the `Publish web app` step in
`.github/workflows/build-and-test.yml`. If you add other places that run `npm` for this
ClientApp (a new CI job, a local dev script, Kudu/Azure App Service build settings, etc.),
set the same environment variable there too until Phase B (Vite migration) removes Webpack 4
entirely.

This is further evidence Phase B shouldn't be deferred indefinitely: the `--openssl-legacy-provider`
flag is itself a deprecated/discouraged workaround flagged for removal in future Node.js
majors, so this is borrowed time, not a fix.

## What was intentionally NOT changed in this pass

- `package.json` dependency versions were left untouched (no React 16→18 bump
  applied) — any edit here would be unverifiable in this environment and risks
  silently breaking the build with no way to detect or recover from it overnight.
- No bundler/tooling files were added or removed.
- No source code behavior changes were made to `ClientApp`.

## Context already in place that supports this work

- `azure-pipelines.yml`'s deprecated `TSLint@1` task was already removed (it broke the
  moment ESLint replaces TSLint anyway, so it had to go either way; see commit that
  also bumped `UseDotNet@2` to .NET 8).
- `WEBSITE_NODE_DEFAULT_VERSION` in all 3 infra templates (Bicep + 2 ARM JSON mirrors)
  is already `~20` (bumped from the EOL Node 16), which both CRA and Vite are
  comfortable with — no infra blocker for either phase above, aside from the
  `REACT_APP_*` → `VITE_*` rename called out in Phase B step 6.

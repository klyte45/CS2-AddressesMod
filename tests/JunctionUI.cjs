// Render the actual panel and label components with canned initial binding values.
// React server rendering skips effects, so this does not require a Cohtml window.
const { createRequire } = require("node:module");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const root = path.resolve(__dirname, "..");
const ui = path.join(root, "_Frontends/UI/k45_adr_vuio");
const load = createRequire(path.join(ui, "package.json"));
const React = load("react");
const ts = load("typescript");
const { renderToStaticMarkup } = load("react-dom/server");
const src = fs.readFileSync(path.join(ui, "src/components/Junctions.tsx"), "utf8");
const translations = new Map(
    fs
        .readFileSync(path.join(root, "BelzontAdr/i18n/i18n.csv"), "utf8")
        .split(/\r?\n/)
        .map((line) => line.split("\t")),
);
const component = {};
const mocks = {
    "@klyte45/vuio-commons": {
        VanillaComponentResolver: {
            instance: { InfoRow: ({ left, right }) => React.createElement("div", null, left, " = ", right) },
        },
        VanillaWidgets: {
            instance: {
                editorItemModule: {},
                StringInputField: ({ value }) => React.createElement("input", { defaultValue: value }),
            },
        },
    },
    "cs2/bindings": { selectedInfo: {} },
    "cs2/ui": { Scrollable: "section" },
    "settings/AdrSettingsPanelId": {},
    "utility/translate": {
        translate: (key) => {
            const value = translations.get("K45::ADR.vuio[" + key + "]");
            assert(value, key);
            return value;
        },
    },
    "./Junctions.module.scss": { default: { primary: "active" } },
};
const compiled = ts.transpileModule(src, {
    compilerOptions: {
        module: ts.ModuleKind.CommonJS,
        jsx: ts.JsxEmit.ReactJSX,
        target: ts.ScriptTarget.ES2020,
    },
}).outputText;
let initial;
mocks.react = { ...React, useState: (x) => React.useState(initial.length ? initial.shift() : x) };
new Function("exports", "require", compiled)(component, (id) => mocks[id] || load(id));
const a = {
    route: "A",
    road: "A-4",
    number: "37",
    meters: 2349,
    distance: "2.3 km",
    range: "2.2–2.4 km",
    nodes: 3,
};
const b = { ...a, route: "B", road: "B-1", number: "14.2B", meters: 14200, distance: "14.2 km" };
const item = {
    id: 42,
    name: "Valley Junction",
    note: "Southbound access",
    approaches: [{ ...a, meters: 2750, distance: "2.8 km" }, a, b],
    error: "",
    ramps: 16,
    nodes: 9,
};
const catalog = { items: [item], distanceRoutes: ["B"], miles: false };
function render(name, props, ...states) {
    initial = states;
    return renderToStaticMarkup(React.createElement(component[name], props));
}
const map = render("JunctionMap", {}, catalog, [{ id: 42, x: 0.4, y: 0.6 }], { active: false });
assert.equal(map.replace(/<[^>]+>/g, ""), "Valley Junction");
const panel = render("JunctionPanel", { route: "B" }, catalog, true);
assert.match(panel, /class="active">By distance/);
const defaultPanel = render("JunctionPanel", { route: "A" }, catalog, true);
assert.match(defaultPanel, /class="active">Sequential/);
const oldCity = render("JunctionPanel", { route: "B" }, { items: [] }, true);
assert.match(oldCity, /class="active">Sequential/);
assert.match(panel, /Valley Junction/);
assert.doesNotMatch(panel, /14\.2B|37/);
const different = render("JunctionPanel", { route: "C" }, catalog, true);
assert.doesNotMatch(different, /Valley Junction/);
const info = render("SelectedJunction", { id: 42 }, catalog);
assert.equal((info.match(/Exit number/g) || []).length, 2);
assert.match(info, /Exit number = 37/);
assert.match(info, /Exit number = 14\.2B/);
assert.match(info, /Mileage = 2\.3 km/);
assert.doesNotMatch(info, /2\.8 km/);
assert.match(info, /Mileage = 14\.2 km/);
assert.match(info, /Southbound access/);
assert.match(info, /16 ramp segments/);
assert.match(info, /Selected nodes 9/);
const reduced = { ...item, approaches: [a, { ...b, road: "Local", route: "", number: "" }], ramps: 7, nodes: 6 };
const applied = render("SelectedJunction", { id: 42 }, { ...catalog, items: [reduced] });
assert.match(applied, /7 ramp segments/);
assert.match(applied, /Selected nodes 6/);
assert.match(applied, /Exit number = 37/);
assert.doesNotMatch(applied, /B-1|14\.2|Interchange/);
const invalid = { ...reduced, error: "highway", ramps: 0, approaches: reduced.approaches.map(x => ({...x, route: ""})) };
const repair = render("SelectedJunction", { id: 42 }, { ...catalog, items: [invalid] });
assert.match(repair, /0 ramp segments/);
assert.match(repair, /Assign a registered highway/);
assert.match(repair, /Southbound access/);
assert.doesNotMatch(repair, /Exit number|Mileage/);
const edit = render("JunctionPicker", { draft: { active: true, item: reduced } });
assert.match(edit, /Range preview/);
assert.match(edit, /Apply changes/);
assert.match(edit, /Discard changes/);
assert.doesNotMatch(edit, /Exit number/);
assert.doesNotMatch(edit, /Only roads using highway rules/);
const filtered = render("JunctionPicker", { draft: { active: true, highwayOnly: true, item } });
assert.match(filtered, /Only roads using highway rules/);
assert.match(filtered, /Ctrl \+ left-click adds one segment/);
assert.match(filtered, /Ctrl \+ right-click removes it/);
assert.doesNotMatch(filtered, /disabled=""/);
const sharedRange = { ...item, nodes: 8 };
const shared = render("JunctionPicker", { draft: { active: true, item: sharedRange } });
assert.match(shared, /Selected nodes 8/);
assert.doesNotMatch(shared, /disabled=""/);
const repeated = render("JunctionPicker", { draft: { active: true, item: { ...sharedRange, error: "overlap" } } });
assert.match(repeated, /each road segment can only be selected once/);
assert.match(repeated, /disabled=""/);
const fork = render("JunctionPicker", { draft: { active: true, item: { ...item,
    approaches: [a, { ...b, range: "2.8–2.8 km → 2.9 km" }] } } });
assert.match(fork, /2.8–2.8 km → 2.9 km/);
for (const error of ["noHighwayPath", "limit"]) {
    const blocked = render("JunctionPicker", { draft: { active: true, highwayOnly: true, item: { ...item, ramps: 0, error } } });
    assert.match(blocked, /1,024/);
    assert.match(blocked, /disabled=""/);
    assert.doesNotMatch(blocked, /Only roads using highway rules/);
}
const picker = render("JunctionPicker", { draft: { active: true, item: { ...item, error: "owned" } } });
assert.match(picker, /A ramp already belongs/);
assert.match(picker, /disabled=""/);
assert.equal(render("JunctionMap", {}, catalog, [{ id: 42, x: 0.4, y: 0.6 }], { active: true }), "");

// Exercise the map click, including the conversion to vanilla entity casing.
async function checkSelection() {
    let selection;
    const hover = [];
    mocks["cs2/bindings"].selectedInfo.selectEntity = (e) => {
        selection = e;
    };
    global.engine = {
        call: async (method, id, enter) => {
            if (method === "k45::adr.junctions.hover") {
                hover.push([id, enter]);
                return;
            }
            assert.equal(method, "k45::adr.junctions.selectionTarget");
            assert.equal(id, 42);
            return { Index: 30, Version: 4 };
        },
    };
    initial = [catalog, [{ id: 42, x: 0.4, y: 0.6 }], { active: false }];
    mocks.react.useState = () => [initial.shift(), () => {}];
    mocks.react.useEffect = () => {};
    mocks.react.useMemo = (factory) => factory();
    const element = component.JunctionMap();
    await element.props.children[0].props.onMouseEnter();
    await element.props.children[0].props.onMouseLeave();
    assert.deepEqual(hover, [[42, true], [42, false]]);
    assert.equal(selection, undefined);
    await element.props.children[0].props.onClick();
    assert.deepEqual(selection, { index: 30, version: 4 });
    console.log("Junction UI checks passed.");
}
checkSelection().catch((error) => {
    console.error(error);
    process.exitCode = 1;
});

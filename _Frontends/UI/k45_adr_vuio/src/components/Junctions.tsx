import { VanillaComponentResolver, VanillaWidgets } from "@klyte45/vuio-commons";
import { selectedInfo } from "cs2/bindings";
import { FocusDisabled } from "cs2/input";
import { Scrollable } from "cs2/ui";
import { useEffect, useMemo, useState } from "react";
import { AdrSettingsPanelId } from "settings/AdrSettingsPanelId";
import { translate } from "utility/translate";
import styles from "./Junctions.module.scss";

type Approach = {
    road: string;
    route: string;
    number: string;
    meters: number;
    distance: string;
    range: string;
    nodes: number;
};
type Junction = {
    id: number;
    name: string;
    note: string;
    ramps: number;
    nodes: number;
    approaches: Approach[];
    error: string;
};
type Catalog = { items: Junction[]; distanceRoutes: string[]; miles: boolean };
type Draft = { active: boolean; pending: boolean; highwayOnly: boolean; message: string; item: Junction };
type Label = { id: number; line: number; x: number; y: number; width: number; height: number };

const prefix = "k45::adr.junctions.";
const t = (key: string) => translate("junctions." + key);
const call = (action: string, ...args: unknown[]) => engine.call(prefix + action, ...args);

// The map, selected info and registry can all be mounted at once. Each owns
// just its listener so opening a panel cannot unsubscribe the map overlay.
function useBinding<T>(key: string) {
    const [value, setValue] = useState<T>();
    useEffect(() => {
        let initial = true;
        const receive = (data: T) => {
            initial = false;
            setValue(data);
        };
        engine.on(prefix + key + "->", receive);
        engine.call(prefix + key + "?").then(data => { if (initial) receive(data); });
        return () => {
            initial = false;
            engine.off(prefix + key + "->", receive);
        };
    }, [key]);
    return value;
}

export const useJunctionDraft = () => useBinding<Draft>("Draft");

export function JunctionNameToggle() {
    const show = useBinding<boolean>("ShowNames");
    const VR = VanillaComponentResolver.instance;
    const VW = VanillaWidgets.instance;
    if (show === undefined) return null;
    return <VR.InfoRow disableFocus left={<>{t("showNames")}</>}
        right={<VW.Checkbox checked={show} onChange={value => void call("showNames", value)} />} />;
}

function highways(item: Junction) {
    const routes = new Map<string, Approach>();
    for (const approach of item.approaches) {
        const current = routes.get(approach.route);
        if (approach.route && (!current || current.meters > approach.meters)) routes.set(approach.route, approach);
    }
    return [...routes.values()];
}

function begin(id: number, registry = false, name = "", note = "") {
    if (registry) VanillaComponentResolver.instance.toggleGamePanel(AdrSettingsPanelId);
    void call("begin", id, name, note);
}

async function inspect(item: Junction, registry = false) {
    if (registry) VanillaComponentResolver.instance.toggleGamePanel(AdrSettingsPanelId);
    const target = await call("selectionTarget", item.id);
    if (target?.Index) selectedInfo.selectEntity({ index: target.Index, version: target.Version });
    else begin(item.id, false, item.name, item.note);
}

function HighwayDetails({ approach }: { approach: Approach }) {
    const VR = VanillaComponentResolver.instance;
    return <div className={styles.route}>
        <div className={styles.shield}>{approach.road}</div>
        <VR.InfoRow left={<>{t("number")}</>} right={<>{approach.number}</>} />
        <VR.InfoRow left={<>{t("mileage")}</>} right={<>{approach.distance}</>} />
    </div>;
}

function Details({ item, draft, close, registry, info }: {
    item: Junction; draft?: Draft; close: () => void; registry?: boolean; info?: boolean;
}) {
    const VW = VanillaWidgets.instance;
    const [name, setName] = useState(item.name);
    const [note, setNote] = useState(item.note);
    const [confirm, setConfirm] = useState(false);
    const [busy, setBusy] = useState(false);
    const [failed, setFailed] = useState(false);
    const routes = highways(item);
    const tooLong = name.length > 100 || note.length > 300;
    const save = async () => {
        if (busy) return;
        setBusy(true);
        try {
            const ok = draft ? await call("commit", name, note) : await call("edit", item.id, name, note);
            if (ok) {
                close();
                // Re-select a surviving ramp. The previously selected road may
                // have just been excluded by this range edit.
                if (draft && item.id) await inspect({ ...item, name, note });
            }
            else setFailed(!draft);
        } catch {
            setFailed(true);
        } finally {
            setBusy(false);
        }
    };
    const message = draft?.message || item.error;
    return (
        <div className={styles.details}>
            <div className={styles.heading}>
                {draft ? t("previewTitle") : t(routes.length > 1 ? "interchange" : "exit")}
                <span>{item.ramps} {t("ramps")}</span>
            </div>
            <div className={styles.summary}>
                <span>{t("rangeCount")} {item.approaches.length}</span>
                <span>{t("nodeCount")} {item.nodes}</span>
            </div>
            {draft && (
                <div className={styles.help}>
                    {t(draft.pending ? "end" : "start")}
                    <div>{t("preview")}</div>
                    {item.approaches.length >= 2 && <div>{t("manual")}</div>}
                </div>
            )}
            {info && !item.error && routes.map(a => <HighwayDetails key={a.route} approach={a} />)}
            {draft && item.approaches.length > 0 && (
                <Scrollable className={styles.approaches}>
                    {item.approaches.map((a, i) => (
                        <div className={styles.row} key={i}>
                            <span>{a.nodes ? a.road || t("local") : t("brokenRange")} · {a.nodes}</span>
                            <span>{a.nodes ? a.range : ""}</span>
                            {draft && <button type="button" title={t("removeRange")} onClick={() => call("removeRange", i)}>×</button>}
                        </div>
                    ))}
                </Scrollable>
            )}
            {draft?.highwayOnly && item.ramps > 0 && <div className={styles.warning}>{t("highwayOnly")}</div>}
            {message && <div className={styles.warning}>{t(message)}</div>}
            {/* The host's pass-through focus controller accepts only one child. */}
            <FocusDisabled>
                <div className={styles.field}>
                    <span>{t("name")}</span>
                    <VW.StringInputField className={VW.editorItemModule.input} value={name} onChange={setName} />
                </div>
                <div className={styles.field}>
                    <span>{t("note")}</span>
                    <VW.StringInputField className={VW.editorItemModule.input} value={note} onChange={setNote} />
                </div>
            </FocusDisabled>
            {(tooLong || failed) && <div className={styles.warning}>{t(tooLong ? "length" : "failed")}</div>}
            {confirm ? (
                <>
                    <div className={styles.warning}>{t("confirm")}</div>
                    <div className={styles.actions}>
                        <button type="button" className={styles.danger} onClick={async () => {
                            await call("delete", item.id);
                            close();
                        }}>{t("remove")}</button>
                        <button type="button" onClick={() => setConfirm(false)}>{t("cancel")}</button>
                    </div>
                </>
            ) : (
                <div className={styles.actions}>
                    <button type="button" className={styles.primary} onClick={save}
                        disabled={busy || !name.trim() || tooLong || !!(draft && (draft.pending || item.error))}>{t(draft && item.id ? "apply" : "save")}</button>
                    {draft ? (
                        <button type="button" onClick={() => call("undo")}>{t("undo")}</button>
                    ) : (
                        <>
                            {!info && <button type="button" onClick={() => { close(); void inspect(item, registry); }}>{t("info")}</button>}
                            <button type="button" onClick={() => { close(); begin(item.id, registry, name, note); }}>{t("ranges")}</button>
                            <button type="button" className={styles.danger} onClick={() => setConfirm(true)}>{t("remove")}</button>
                        </>
                    )}
                    <button type="button" onClick={() => draft ? call("cancel") : close()}>{t(draft && item.id ? "discard" : "cancel")}</button>
                </div>
            )}
        </div>
    );
}

export function SelectedJunction({ id }: { id: number }) {
    const item = useBinding<Catalog>("Catalog")?.items.find(row => row.id === id);
    if (!item) return null;
    return <div className={styles.panel}>
        <Details key={id} item={item} info close={() => selectedInfo.clearSelection()} />
    </div>;
}

export function JunctionPicker({ draft }: { draft: Draft }) {
    return <div className={styles.panel}>
        <Details item={draft.item} draft={draft} close={() => {}} />
    </div>;
}

export function JunctionPanel({ route, registry = false }: { route?: string; registry?: boolean }) {
    const catalog = useBinding<Catalog>("Catalog");
    const [open, setOpen] = useState(false);
    const [selected, setSelected] = useState<number>();
    const rows = (catalog?.items ?? []).map(item => ({
        item, approach: highways(item).find(a => a.route === route)
    })).filter(row => !route || row.approach)
        .sort((a, b) => (a.approach?.meters ?? 0) - (b.approach?.meters ?? 0) || a.item.id - b.item.id);
    const distance = !!route && catalog?.distanceRoutes?.includes(route);
    const current = rows.find(row => row.item.id === selected)?.item;
    return <div className={styles.panel}>
        <button type="button" className={styles.toggle} onClick={() => setOpen(!open)}>
            <span>{t("title") + " (" + rows.length + ")"}</span>
            <span>{open ? "−" : "+"}</span>
        </button>
        {open && <>
            {route && <div className={styles.actions}>
                <button type="button" className={!distance ? styles.primary : ""} onClick={() => call("numberByDistance", route, false)}>{t("sequence")}</button>
                <button type="button" className={distance ? styles.primary : ""} onClick={() => call("numberByDistance", route, true)}>
                    {t("distance")} ({catalog?.miles ? "mi" : "km"})
                </button>
            </div>}
            {current ? <Details key={current.id} item={current} close={() => setSelected(undefined)} registry={registry} /> : (
                <>
                    {rows.length > 0 && <Scrollable className={styles.list}>
                        {rows.map(({ item }) => (
                            <button type="button" key={item.id} className={styles.entry} onClick={() => setSelected(item.id)}>
                                <span className={styles.name}>{item.name}</span>
                                <span>{item.error ? t("repair") : "›"}</span>
                            </button>
                        ))}
                    </Scrollable>}
                    <button type="button" className={styles.create} onClick={() => begin(0, registry)}>{t("mark")}</button>
                </>
            )}
        </>}
    </div>;
}

export function JunctionMap() {
    const catalog = useBinding<Catalog>("Catalog");
    const labels = useBinding<Label[]>("Labels");
    const draft = useJunctionDraft();
    const index = useMemo(() => new Map(catalog?.items.map(i => [i.id, i])), [catalog]);
    // A disappearing map layer can unmount without a mouse-leave event.
    useEffect(() => () => { void call("hover", 0, false); }, []);
    if (draft?.active || !catalog || !labels?.length) return null;
    return <div className={styles.layer}>
        {labels.map(p => {
            const item = index.get(p.id);
            if (!item) return null;
            return <button key={item.id + "-" + p.line} type="button" className={styles.label}
                aria-label={item.name}
                style={{ left: (p.x * 100) + "%", top: (p.y * 100) + "%",
                    width: (p.width * 100) + "%", height: (p.height * 100) + "%" }}
                onMouseEnter={() => call("hover", item.id, true)}
                onMouseLeave={() => call("hover", item.id, false)}
                onClick={() => inspect(item)} />;
        })}
    </div>;
}

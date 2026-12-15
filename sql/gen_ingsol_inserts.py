"""
Generates sql/INGSOL_RateSetup_Inserts.sql: a plain, readable list of INSERT / UPDATE
statements for the Ingredient Solutions rate set-up, built from CSV exports of the
WarehouseBillingModule tables (no header row, SELECT * column order).

The mapping (rate card line -> FTA template, rate) is read from INGSOL_RateSetup.sql so
both scripts stay in step. The reuse rule is the same as in that script.

Usage:
    python3 -I gen_ingsol_inserts.py <folder with the CSV exports> [output.sql]

Expected file names in the folder (any prefix is fine, e.g. "838ec3c7-RateCollection.csv"):
    RateCollection.csv, RateCode.csv, TableRate.csv, DevanLookup.csv, owner.csv,
    RateCollectionDefn.csv
"""
import csv
import glob
import os
import re
import sys
from decimal import Decimal

HERE = os.path.dirname(os.path.abspath(__file__))
SRC_SQL = os.path.join(HERE, "INGSOL_RateSetup.sql")

DEFN_PUBLIC_ID = "INGSOL"
COMPANY_ID = "19"
INGSOL_OWNER_ID = "19"
FALLBACK_TABLERATE_RATECODE = "65"   # FTA LOADIN_PAL, for templates without a TableRate


def load(folder, name):
    hits = [p for p in glob.glob(os.path.join(folder, "*")) if p.lower().endswith(name.lower())]
    if len(hits) != 1:
        sys.exit(f"Expected exactly one *{name} in {folder}, found {len(hits)}")
    with open(hits[0], encoding="utf-8-sig", newline="") as f:
        return [r for r in csv.reader(f) if r]


def q(v):
    """SQL literal from a CSV value."""
    if v == "NULL":
        return "NULL"
    if re.fullmatch(r"-?\d+(\.\d+)?", v):
        return v
    return "'" + v.replace("'", "''") + "'"


def s(v):
    return "'" + v.replace("'", "''") + "'"


def money(v):
    return f"{Decimal(v):.2f}"


def var(code):
    return "@RC_" + re.sub(r"\W", "_", code)


def read_map():
    text = open(SRC_SQL, encoding="utf-8").read()
    block = text[text.index("INSERT INTO @Map (TemplateRCID"):text.index("/* Every template must exist")]
    rows = re.findall(
        r"\(\s*(\d+),\s*(\d+),\s*'([^']+)',\s*'([^']*)',\s*(NULL|\d+),\s*([\d.]+|NULL)\s*,\s*([\d.]+|NULL)\s*,\s*'([^']*)'\)",
        block)
    if not rows:
        sys.exit("Could not read the @Map block")
    return [dict(tpl_rc=a, tpl_code=b, code=c, desc=d, func=e, basic=f, unit=g, card=h)
            for a, b, c, d, e, f, g, h in rows]


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    folder = sys.argv[1]
    out_path = sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, "INGSOL_RateSetup_Inserts.sql")

    rcoll = {r[0]: r for r in load(folder, "RateCollection.csv")}
    rcode = {r[0]: r for r in load(folder, "RateCode.csv")}
    trate = load(folder, "TableRate.csv")
    devan = load(folder, "DevanLookup.csv")
    owner = {r[0]: r for r in load(folder, "owner.csv")}
    defns = load(folder, "RateCollectionDefn.csv")

    defn = [d for d in defns if d[1] == COMPANY_ID and d[2] == DEFN_PUBLIC_ID and d[11] == "0"]
    if len(defn) != 1:
        sys.exit("INGSOL RateCollectionDefn row not found in the export")
    defn_id = defn[0][0]
    if any(r[2] == defn_id and r[15] == "0" for r in rcoll.values()):
        sys.exit(f"RateCollection already has rows for defn {defn_id}")

    live_tr = {}
    for t in trate:
        if t[12] == "0":
            live_tr.setdefault(t[1], []).append(t)

    # functions each existing rate code is used for (live rows only)
    used_for = {}
    for r in rcoll.values():
        if r[15] == "0":
            used_for.setdefault(r[5], set()).add(r[4])

    mapping = read_map()
    created = {}     # signature -> variable of a rate code created in this run
    lines = []
    summary = []

    for m in mapping:
        trc = rcoll[m["tpl_rc"]]
        tcode = rcode[m["tpl_code"]]
        func = trc[4] if m["func"] == "NULL" else m["func"]
        basic = money(m["basic"]) if m["basic"] != "NULL" else money(tcode[5])
        unit = money(m["unit"]) if m["unit"] != "NULL" else None

        tr_src = None
        if unit is not None:
            src = live_tr.get(m["tpl_code"]) or live_tr.get(FALLBACK_TABLERATE_RATECODE)
            if not src or len(src) != 1:
                sys.exit(f"No single TableRate template for {m['code']}")
            tr_src = src[0]

        sig = (tcode[3], Decimal(tcode[4]), Decimal(basic), tcode[6], tcode[18],
               Decimal(unit) if unit else None, tr_src[2] if tr_src else None, tr_src[3] if tr_src else None)

        # 1) existing code of another client, same charge kind and identical rate
        reuse_existing = None
        for rid, r in sorted(rcode.items(), key=lambda kv: (kv[1][1] != m["code"], int(kv[0]))):
            if r[16] != "0" or r[17] != "NULL" or func not in used_for.get(rid, set()):
                continue
            ts = live_tr.get(rid, [])
            rsig = (r[3], Decimal(r[4]), Decimal(r[5]), r[6], r[18],
                    Decimal(ts[0][4]) if len(ts) == 1 else None,
                    ts[0][2] if len(ts) == 1 else None, ts[0][3] if len(ts) == 1 else None)
            if len(ts) > 1 or (unit is None and ts) or (unit is not None and (len(ts) != 1 or ts[0][13] != "NULL")):
                continue
            if rsig == sig:
                reuse_existing = rid
                break

        lines.append("")
        lines.append(f"-- {m['card']}")
        rate_txt = f"${unit} per unit (TableRate)" if unit else f"${basic} flat (Basic)"
        lines.append(f"--   {m['code']}  {rate_txt}")

        if reuse_existing:
            rc_ref = reuse_existing
            action = f"reuses existing RateCode {reuse_existing} ({rcode[reuse_existing][1]})"
            lines.append(f"--   {action}")
        elif sig in created:
            rc_ref = created[sig]
            action = f"reuses {created[sig]} created above (same rate)"
            lines.append(f"--   {action}")
        else:
            v = var(m["code"])
            created[sig] = v
            rc_ref = v
            action = "new RateCode" + (" + TableRate" if unit else "")
            lines.append(
                "INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, "
                "NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, "
                "LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)")
            lines.append(
                f"VALUES ({s(m['code'])}, {s(m['desc'])}, {q(tcode[3])}, {q(tcode[4])}, {basic}, {q(tcode[6])}, "
                f"{q(tcode[7])}, {q(tcode[8])}, {q(tcode[9])}, @Now, 'manual', {q(tcode[12])}, "
                f"@Now, 'manual', {q(tcode[15])}, 0, NULL, {q(tcode[18])});")
            lines.append(f"SET {v} = SCOPE_IDENTITY();")
            if unit:
                lines.append(
                    "INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, "
                    "CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, "
                    "LastAmendedUserID, DeletedFlag, DateOfChange)")
                lines.append(
                    f"VALUES ({v}, {q(tr_src[2])}, {q(tr_src[3])}, {unit}, 0, @Now, 'manual', {q(tr_src[8])}, "
                    f"@Now, 'manual', {q(tr_src[11])}, 0, NULL);")

        lines.append(
            "INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, "
            "RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, "
            "LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)")
        lines.append(
            f"VALUES ({q(trc[1])}, @DefnID, {s(m['code'])}, {func}, {rc_ref}, {s(m['desc'])}, {q(trc[7])}, 0, "
            f"@Now, {q(trc[10])}, {q(trc[11])}, @Now, {q(trc[13])}, {q(trc[14])}, 0, NULL);")
        summary.append((m["code"], rate_txt, action))

    # ---- DevanLookup ------------------------------------------------------------------------
    codes = {m["code"] for m in mapping}
    mine = [d for d in devan if d[2] == INGSOL_OWNER_ID and d[14] == "0"]
    to_delete = [d for d in mine if d[7] not in codes]
    loose20 = [d for d in mine if d[7] == "DEVAN20L999SKU"]
    if not loose20:
        sys.exit("INGSOL has no live DEVAN20L999SKU DevanLookup row to copy for the jib row")
    j = loose20[0]

    o = owner[INGSOL_OWNER_ID]

    var_decl = sorted(set(created.values()))
    out = []
    out.append(f"""/* =====================================================================================
   Ingredient Solutions (INGSOL) – rate set-up as a plain list of statements
   GENERATED by sql/gen_ingsol_inserts.py from the table exports. Same mapping and reuse
   rules as INGSOL_RateSetup.sql. Do not edit by hand: change the mapping there and re-run.

   Run the WHOLE file in one go (the new RateCode IDs are carried in variables).
   It ends with ROLLBACK: check the output, then swap ROLLBACK for COMMIT.
   ===================================================================================== */

SET NOCOUNT ON;
SET XACT_ABORT ON;

USE [WarehouseBillingModule];

BEGIN TRANSACTION;

DECLARE @Now    datetime = GETDATE();
DECLARE @DefnID int      = {defn_id};      -- RateCollectionDefn INGSOL / Ingredient Solutions

IF NOT EXISTS (SELECT 1 FROM dbo.RateCollectionDefn WHERE ID = @DefnID AND PublicID = 'INGSOL' AND DeletedFlag = 0)
    THROW 50001, 'RateCollectionDefn ID {defn_id} is not INGSOL.', 1;
IF EXISTS (SELECT 1 FROM dbo.RateCollection WHERE RateCollectionDefnID = @DefnID AND DeletedFlag = 0)
    THROW 50002, 'INGSOL already has RateCollection rows. Has this already been run?', 1;

DECLARE {', '.join(v + ' int' for v in var_decl)};

/* =====================================================================================
   1. RateCode / TableRate / RateCollection – one block per rate card line
   ====================================================================================="""
               + "*/")
    out.extend(lines)
    out.append(f"""

/* =====================================================================================
   2. DevanLookup
   ===================================================================================== */

-- 2a. Soft-delete INGSOL's *30SKU rows (no SKU limit on this rate card; INGSOL has no
--     *30SKU rate codes, so these would pick a code with no rate and charge nothing)
UPDATE dbo.DevanLookup
   SET DeletedFlag = 1, LastAmendedDateTime = @Now, LastAmendedMethod = 'manual'
 WHERE ID IN ({', '.join(d[0] for d in to_delete)})   -- {', '.join(d[7] for d in to_delete)}
   AND OwnerID = {INGSOL_OWNER_ID};

-- 2b. Jib unload type. ContainerUnloadType's columns aren't in the exports I have, so this
--     one isn't written out: add the "Jib Unload" row (1 = Pallet, 2 = Loose, 3 = Oil drums),
--     then put its ID here.
DECLARE @JibTypeID int = NULL;   -- <<< set to the new ContainerUnloadType ID

-- 2c. 20' jib row, copy of INGSOL's DEVAN20L999SKU row (ID {j[0]}) with the jib type
IF @JibTypeID IS NULL
    PRINT '*** 2c skipped: set @JibTypeID ***';
ELSE
    INSERT INTO dbo.DevanLookup (CompanyID, OwnerID, SiteID, ContainerSizeID, ContainerUnloadTypeID, MaximumSKUCount,
                                 RateCollectionRateChargeCode, CreatedDateTime, CreatedMethod, CreatedUserID,
                                 LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
    VALUES ({q(j[1])}, {q(j[2])}, {q(j[3])}, {q(j[4])}, @JibTypeID, {q(j[6])},
            'DEVAN20J999SKU', @Now, 'manual', {q(j[10])}, @Now, 'manual', {q(j[13])}, 0);

/* =====================================================================================
   3. Owner {INGSOL_OWNER_ID} ({o[3]}): rate collection is {o[11]} / {o[13]} today -> {defn_id}
   ===================================================================================== */
UPDATE dbo.Owner
   SET CurrentRateCollectionDefnID = @DefnID,
       NewRateCollectionDefnID     = @DefnID,
       LastAmendedDateTime         = @Now
 WHERE ID = {INGSOL_OWNER_ID};

/* =====================================================================================
   CHECK
   ===================================================================================== */
SELECT rc.ID, rc.RateChargeCode, rc.RateFunctionID, rc.Description, r.ID AS RateCodeID, r.RateCode,
       r.Basic, r.IncludedUnits, r.ApplyFuelLevy, t.TableBreak, t.TableUnits, t.TableCharge
FROM dbo.RateCollection rc
JOIN dbo.RateCode r       ON r.ID = rc.RateCodeID
LEFT JOIN dbo.TableRate t ON t.RateID = r.ID AND t.DeletedFlag = 0
WHERE rc.RateCollectionDefnID = @DefnID
ORDER BY rc.ID;

SELECT * FROM dbo.DevanLookup WHERE OwnerID = {INGSOL_OWNER_ID} ORDER BY DeletedFlag, ID;

SELECT ID, Name, CurrentRateCollectionDefnID, NewRateCollectionDefnID FROM dbo.Owner WHERE ID = {INGSOL_OWNER_ID};

ROLLBACK TRANSACTION;      -- <<< change to COMMIT TRANSACTION; once the output is right
""")
    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out))

    for code, rate, action in summary:
        print(f"{code:24} {rate:30} {action}")
    print(f"\nDevanLookup soft-delete: {[d[0] for d in to_delete]}   jib copied from row {j[0]}")
    print(f"Written: {out_path}")


if __name__ == "__main__":
    main()

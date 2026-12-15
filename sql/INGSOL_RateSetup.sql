/* =====================================================================================
   Ingredient Solutions (INGSOL) – rate set-up
   Rate card: "Ingredient Solutions Australia - 061025.xlsx"
   Template:  FTA Food Solutions (RateCollectionDefnID = 2)

   What this script does (single batch, single transaction):
     Step 1a  RateCollectionDefn  – INGSOL row (skipped if it already exists; it does: ID 4)
     Step 1b  RateCollection      – copies the FTA rows that the rate card needs, plus a new
                                    DEVAN20J999SKU row for the jib unload
     Step 2   RateCode            – copies the FTA RateCode for each row, sets the new rate,
                                    then updates RateCollection.RateCodeID to point at it
     Step 3   TableRate           – per-unit rates: copies the template's TableRate row(s)
                                    and sets TableCharge to the rate card value
     Step 4   DevanLookup         – removes INGSOL's *30SKU rows (no SKU limit on this card)
                                    and adds the jib unload row

   TableRate and DevanLookup are copied column by column (read from sys.columns), so the
   script does not need to know every column in those two tables.

   SAFETY: it runs as a DRY RUN by default. It shows the result and then ROLLS BACK.
           Set @Commit = 1 (at the bottom) only once the output looks right.
   ===================================================================================== */

SET NOCOUNT ON;
SET XACT_ABORT ON;

USE [WarehouseBillingModule];

BEGIN TRANSACTION;

DECLARE @Now            datetime = GETDATE();
DECLARE @CompanyID      int      = 19;
DECLARE @FTADefnID      int      = 2;

DECLARE @FTAOwnerID     int      = 6;     -- Owner 06400 FTA FOOD SOLUTIONS PTY LTD
DECLARE @INGSOLOwnerID  int      = 19;    -- Owner 07690 INGREDIENT SOLUTIONS AUSTRALIA PTY LTD

/* >>> FILL IN for the jib unload (Step 4c) <<<
   The ID of the new "Jib" devan type, created in the table that holds the devan types
   (1 = Pallet, 2 = Loose, 3 = Oil drums). Left NULL, Step 4c is skipped.            */
DECLARE @JibDevanTypeID int      = NULL;

/* TableRate template to fall back on when an FTA RateCode has no TableRate row of its own
   (only FTA's storage code 50 has none). 65 = FTA LOADIN_PAL.                              */
DECLARE @FallbackTableRateCodeID int = 65;

/* =====================================================================================
   STEP 1a – RateCollectionDefn
   ===================================================================================== */
IF NOT EXISTS (SELECT 1 FROM dbo.RateCollectionDefn
               WHERE CompanyID = @CompanyID AND PublicID = 'INGSOL' AND DeletedFlag = 0)
BEGIN
    INSERT INTO dbo.RateCollectionDefn
          (CompanyID, PublicID, Description, SortOrder,
           CreatedDateTime, CreatedMethod, CreatedUserID,
           LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
    SELECT @CompanyID, 'INGSOL', 'Ingredient Solutions', ISNULL(MAX(SortOrder), 0) + 1,
           @Now, 'manual', 1,
           @Now, 'manual', 1, 0
    FROM dbo.RateCollectionDefn
    WHERE CompanyID = @CompanyID;
END;

DECLARE @DefnID int = (SELECT ID FROM dbo.RateCollectionDefn
                       WHERE CompanyID = @CompanyID AND PublicID = 'INGSOL' AND DeletedFlag = 0);

IF EXISTS (SELECT 1 FROM dbo.RateCollection WHERE RateCollectionDefnID = @DefnID AND DeletedFlag = 0)
    THROW 50001, 'INGSOL already has RateCollection rows. Has this script already been run?', 1;

IF COLUMNPROPERTY(OBJECT_ID('dbo.RateCollection'), 'ID', 'IsIdentity') <> 1
OR COLUMNPROPERTY(OBJECT_ID('dbo.RateCode'),       'ID', 'IsIdentity') <> 1
    THROW 50002, 'RateCollection.ID / RateCode.ID is not an IDENTITY column. This script needs a change before it can run.', 1;

/* =====================================================================================
   Rate card -> template mapping
   TemplateRCID       = FTA RateCollection.ID to copy
   TemplateRateCodeID = FTA RateCode.ID to copy (usually the one the FTA row points at)
   FunctionID         = NULL keeps the template's RateFunctionID
   Basic              = flat charge (per order / per container). Rounded to 2dp.
   TableCharge        = per-unit charge, written to TableRate. Rounded to 4dp (the column's scale).
   ===================================================================================== */
DECLARE @Map TABLE (
    Seq                 int IDENTITY(1,1) PRIMARY KEY,
    TemplateRCID        int            NOT NULL,
    TemplateRateCodeID  int            NOT NULL,
    ChargeCode          varchar(50)    NOT NULL,
    Description         varchar(100)   NOT NULL,
    FunctionID          int            NULL,
    Basic               decimal(18,5)  NULL,
    TableCharge         decimal(18,5)  NULL,
    CardLine            varchar(100)   NOT NULL,
    NewRCID             int            NULL,
    NewRateCodeID       int            NULL
);

INSERT INTO @Map (TemplateRCID, TemplateRateCodeID, ChargeCode, Description, FunctionID, Basic, TableCharge, CardLine)
VALUES
-- ---------------- INBOUND -----------------------------------------------------------------------------------
 ( 77, 74, 'MAN_RECEIPT',          'Manual Receipt',                         NULL, 18.15469 , NULL    , 'A14 Inwards receipt processing fee'),
 ( 88, 70, 'RECEIPT_PRIORITY',     'Priority Receipt',                       NULL, 112.68799, NULL    , 'A121 Priority GRAs'),
 ( 74, 65, 'LOADIN_PAL',           'Inwards Pallet Unloading',               NULL, NULL     , 3.56648 , 'A19 Inwards pallet unloading'),
 ( 47, 40, 'LOADIN_CTN',           'Inwards Carton Unloading',               NULL, NULL     , 1.45023 , 'A20 Inwards carton unloading'),
 ( 48, 41, 'DEVAN20L999SKU',       'Container Unloading 20 Loose Drums',     NULL, 445.12292, NULL    , 'A26 Container unloading 20 (L)'),
 ( 49, 42, 'DEVAN20P999SKU',       'Container Unloading 20 Pallet',          NULL, 157.76318, NULL    , 'A27 Container unloading 20 (P)'),
 ( 48, 41, 'DEVAN20J999SKU',       'Container Unloading 20 Jib Bulk Bags',   NULL, 219.74694, NULL    , 'A28 Container unloading 20 (#S) jib  ** NEW CODE **'),
 ( 50, 43, 'DEVAN40L999SKU',       'Container Unloading 40 Loose',           NULL, 557.81090, NULL    , 'A32 Container unloading 40 (L)'),
 ( 51, 44, 'DEVAN40P999SKU',       'Container Unloading 40 Pallet',          NULL, 332.43493, NULL    , 'A33 Container unloading 40 (P)'),
 ( 52, 78, 'WRAPIN_PAL',           'Inwards Pallet Wrapping',                NULL, NULL     , 4.78038 , 'A36 Inwards pallet wrapping'),
 ( 53, 45, 'PUTAWAY_PAL',          'Putaway Pallet',                         NULL, NULL     , 3.56648 , 'A40 Put away pallet'),
 ( 54, 46, 'PUTAWAY_CTN',          'Putaway Carton',                         NULL, NULL     , 0.96682 , 'A41 Put away carton'),
 ( 56, 48, 'PAL_ISSUE',            'Pallet Issue',                           NULL, NULL     , 1.81547 , 'A48 Pallet issue fee'),
 ( 55, 47, 'CONLIFT',              'Container Lift',                         NULL, NULL     , 50.71000, 'A49 Container lift charge (+ fuel levy)'),
-- ---------------- STORAGE (TemplateRateCodeID 50 = FTA STG_PAL_120_120_180) --------------------------------
 ( 57, 50, 'STG_PAL_120_120_180',  'Storage 1.2 x 1.2 x 1.8 Dry <1000Kg',    NULL, NULL     , 4.58640 , 'A53 Storage per pallet (dry)'),
 ( 58, 50, 'STG_PAL_TC_120_120_180','Storage Temp Ctrl 1.2 x 1.2 x 1.8 <1000Kg', NULL, NULL , 6.21920 , 'A56 Storage per pallet (TC)'),
 ( 57, 50, 'STG_PAL_DG_120_120_180','Storage DG 1.2 x 1.2 x 1.8 <1000Kg',    NULL, NULL     , 5.64720 , 'A78 Storage per pallet (DG)'),
 ( 60, 52, 'PALHIRE_CHEPLOS',      'Pallet Hire Chep/Loscam',                NULL, NULL     , 1.22720 , 'A80 Pallet hire'),
 ( 90, 71, 'PALHIRE_PLASTIC',      'Pallet Hire Plastic',                    NULL, NULL     , 3.42160 , 'A81 Pallet hire (plastic)'),
-- ---------------- ORDER FULFILMENT --------------------------------------------------------------------------
 ( 63, 55, 'ORDER_MAN',            'Manual Order',                           NULL, 9.62521  , NULL    , 'A85 Order processing fee'),   -- FTA row 63 points at RateCode 56 (Priority) - wrong; use 55
 ( 62, 81, 'ORDER_EDI',            'EDI Order',                              NULL, 4.78038  , NULL    , 'A86 EDI order processing fee'),
 ( 75, 56, 'ORDER_PRIORITY',       'Priority Order',                         NULL, 28.17737 , NULL    , 'A88 Priority order fee'),
 ( 64, 57, 'PICK_PAL',             'Full Pallet Pick',                       NULL, NULL     , 3.56648 , 'A89 Full pallet pick'),
 ( 66, 58, 'PICK_CTN',             'Carton Pick',                            NULL, NULL     , 0.96682 , 'A91 Inner/unit pick'),
 ( 67, 59, 'WRAPOUT_PAL',          'Outwards Pallet Wrapping',               NULL, NULL     , 4.78038 , 'A96 Outwards pallet wrapping'),
 ( 68, 60, 'LABELOUT',             'Outwards Labelling',                     NULL, NULL     , 0.41895 , 'A99 Outwards labeling'),
-- ---------------- DESPATCH ----------------------------------------------------------------------------------
 ( 69, 61, 'LOADOUT_PAL',          'Truckload Pallet',                       NULL, NULL     , 3.56648 , 'A101 Truckload pallet'),
 ( 70, 62, 'LOADOUT_CTN',          'Truckload Carton',                       NULL, NULL     , 0.96682 , 'A103 Truckload carton'),
 ( 71, 63, 'CONNOTE_MAN',          '3rd Party Connote',                      NULL, NULL     , 9.07734 , 'A109 3rd party con note preparation'),
 -- PAL_DELAY is billed per pallet per DAY (OrderDataHolder qty = PalletHireDelayDays). The card is per WEEK,
 -- so 1.21389 / 7 = 0.17341. FTA did the same: its TableRate is 0.1350 (= 0.945 / 7).
 ( 72, 64, 'PAL_DELAY',            'Delay Pallet',                           NULL, NULL     , 0.17341 , 'A110 Delay pallet charge ($1.21389/wk = /7 per day)'),
-- ---------------- VALUE ADDED -------------------------------------------------------------------------------
 ( 83, 76, 'STRAPOUT_PAL',         'Strap out Pallet',                       NULL, NULL     , 6.70327 , 'A124 Pallet strapping'),
 ( 84, 68, 'CAPOUT_PAL',           'Pallet cap Outbound',                    NULL, NULL     , 1.12795 , 'A125 Pallet capping'),
 (101, 92, 'PAL_PLAS_PURCH',       'Plastic Pallet purchase',                NULL, NULL     , 32.76438, 'A127 Plastic pallet purchase (2nd hand)');

/* Every template must exist and belong to FTA */
IF EXISTS (SELECT 1 FROM @Map m
           LEFT JOIN dbo.RateCollection rc ON rc.ID = m.TemplateRCID AND rc.RateCollectionDefnID = @FTADefnID
           WHERE rc.ID IS NULL)
    THROW 50003, 'A TemplateRCID in @Map is not an FTA RateCollection row.', 1;

IF EXISTS (SELECT 1 FROM @Map m LEFT JOIN dbo.RateCode r ON r.ID = m.TemplateRateCodeID WHERE r.ID IS NULL)
    THROW 50004, 'A TemplateRateCodeID in @Map does not exist in RateCode.', 1;

/* =====================================================================================
   STEP 1b – RateCollection (copied from FTA; RateCodeID set in Step 2)
   MERGE ... ON 1 = 0 is only used so OUTPUT can return Seq next to the new ID.
   ===================================================================================== */
DECLARE @RCOut TABLE (Seq int, NewID int);

MERGE INTO dbo.RateCollection AS t
USING (SELECT m.Seq, m.ChargeCode, m.Description AS NewDescription, m.FunctionID, rc.*
       FROM @Map m
       JOIN dbo.RateCollection rc ON rc.ID = m.TemplateRCID) AS s
   ON 1 = 0
WHEN NOT MATCHED THEN
    INSERT (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description,
            SecondarySort, NewRateCodeID,
            CreatedDateTime, CreatedMethod, CreatedUserID,
            LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
    VALUES (s.CompanyID, @DefnID, s.ChargeCode, ISNULL(s.FunctionID, s.RateFunctionID), 0, s.NewDescription,
            s.SecondarySort, 0,
            @Now, s.CreatedMethod, s.CreatedUserID,
            @Now, s.LastAmendedMethod, s.LastAmendedUserID, 0, NULL)
OUTPUT s.Seq, inserted.ID INTO @RCOut (Seq, NewID);

UPDATE m SET NewRCID = o.NewID FROM @Map m JOIN @RCOut o ON o.Seq = m.Seq;

/* =====================================================================================
   STEP 2 – RateCode (copied from FTA's RateCode, new rate, then linked back)
   ===================================================================================== */
DECLARE @RCodeOut TABLE (Seq int, NewID int);

MERGE INTO dbo.RateCode AS t
USING (SELECT m.Seq, m.ChargeCode, m.Description AS NewDescription, m.Basic AS NewBasicValue, r.*
       FROM @Map m
       JOIN dbo.RateCode r ON r.ID = m.TemplateRateCodeID) AS s
   ON 1 = 0
WHEN NOT MATCHED THEN
    INSERT (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits,
            NewMinimumCharge, NewBasic, NewIncludedUnits,
            CreatedDateTime, CreatedMethod, CreatedUserID,
            LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID,
            DeletedFlag, DateOfChange, ApplyFuelLevy)
    VALUES (s.ChargeCode, s.NewDescription, s.RateType, s.MinimumCharge,
            CASE WHEN s.NewBasicValue IS NULL THEN s.Basic ELSE ROUND(s.NewBasicValue, 2) END,
            s.IncludedUnits,                       -- devan = 99999 (no limit), per-order = 1, per-unit = 0
            s.NewMinimumCharge, s.NewBasic, s.NewIncludedUnits,
            @Now, 'manual', s.CreatedUserID,
            @Now, 'manual', s.LastAmendedUserID,
            0, NULL, s.ApplyFuelLevy)              -- CONLIFT keeps ApplyFuelLevy = 1
OUTPUT s.Seq, inserted.ID INTO @RCodeOut (Seq, NewID);

UPDATE m SET NewRateCodeID = o.NewID FROM @Map m JOIN @RCodeOut o ON o.Seq = m.Seq;

UPDATE rc
   SET RateCodeID          = m.NewRateCodeID,
       LastAmendedDateTime = @Now
FROM dbo.RateCollection rc
JOIN @Map m ON m.NewRCID = rc.ID;

/* =====================================================================================
   STEP 3 – TableRate (per-unit charges)
   Copies the template RateCode's TableRate row (TableBreak 9999, tier 1), and sets
   RateID -> new RateCode, TableCharge -> rate card value, any New... column -> 0
   (so FTA's pending values aren't carried over).
   ===================================================================================== */
IF COL_LENGTH('dbo.TableRate', 'RateID') IS NULL OR COL_LENGTH('dbo.TableRate', 'TableCharge') IS NULL
    THROW 50008, 'TableRate has no RateID / TableCharge column. Check the column names in Step 3.', 1;

DECLARE @TRCols nvarchar(max), @TRSel nvarchar(max), @TRFilter nvarchar(200) = N'';

SELECT @TRCols = STUFF((
        SELECT N',' + QUOTENAME(c.name)
        FROM sys.columns c
        WHERE c.object_id = OBJECT_ID('dbo.TableRate') AND c.is_identity = 0 AND c.is_computed = 0
        ORDER BY c.column_id
        FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, N'');

SELECT @TRSel = STUFF((
        SELECT N',' + CASE c.name
                        WHEN 'RateID'              THEN N'@NewRateCodeID'
                        WHEN 'TableCharge'         THEN N'@TableCharge'
                        WHEN 'CreatedDateTime'     THEN N'@Now'
                        WHEN 'LastAmendedDateTime' THEN N'@Now'
                        WHEN 'CreatedMethod'       THEN N'''manual'''
                        WHEN 'LastAmendedMethod'   THEN N'''manual'''
                        WHEN 'DateOfChange'        THEN N'NULL'
                        ELSE CASE WHEN c.name LIKE 'New%' THEN N'0' ELSE QUOTENAME(c.name) END END
        FROM sys.columns c
        WHERE c.object_id = OBJECT_ID('dbo.TableRate') AND c.is_identity = 0 AND c.is_computed = 0
        ORDER BY c.column_id
        FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, N'');

IF COL_LENGTH('dbo.TableRate', 'DeletedFlag') IS NOT NULL
    SET @TRFilter = N' AND DeletedFlag = 0';

DECLARE @TRSql nvarchar(max) =
    N'INSERT INTO dbo.TableRate (' + @TRCols + N') SELECT ' + @TRSel +
    N' FROM dbo.TableRate WHERE RateID = @SrcRateCodeID' + @TRFilter + N';';

DECLARE @Seq int = 0, @SrcRateCodeID int, @NewRateCodeID int, @TableCharge decimal(18,5), @Code varchar(50), @Cnt int, @Msg nvarchar(400);

WHILE 1 = 1
BEGIN
    SELECT TOP (1) @Seq = Seq, @SrcRateCodeID = TemplateRateCodeID, @NewRateCodeID = NewRateCodeID,
                   @TableCharge = TableCharge, @Code = ChargeCode
    FROM @Map WHERE Seq > @Seq AND TableCharge IS NOT NULL ORDER BY Seq;
    IF @@ROWCOUNT = 0 BREAK;

    SELECT @Cnt = COUNT(*) FROM dbo.TableRate WHERE RateID = @SrcRateCodeID;
    IF @Cnt = 0
    BEGIN
        SET @SrcRateCodeID = @FallbackTableRateCodeID;
        SELECT @Cnt = COUNT(*) FROM dbo.TableRate WHERE RateID = @SrcRateCodeID;
    END;

    IF @Cnt = 0
    BEGIN
        SET @Msg = N'No TableRate template found for ' + @Code + N' (and none on the fallback RateCode).';
        THROW 50005, @Msg, 1;
    END;
    IF @Cnt > 1
    BEGIN
        SET @Msg = N'TableRate template for ' + @Code + N' has more than one tier. Check it before copying a single rate onto every tier.';
        THROW 50006, @Msg, 1;
    END;

    SET @TableCharge = ROUND(@TableCharge, 4);

    EXEC sp_executesql @TRSql,
         N'@NewRateCodeID int, @TableCharge decimal(18,5), @Now datetime, @SrcRateCodeID int',
         @NewRateCodeID, @TableCharge, @Now, @SrcRateCodeID;
END;

/* =====================================================================================
   STEP 4 – DevanLookup
   DevanLookup columns, in table order: ID, CompanyID, OwnerID, <flag>, ContainerSizeID,
   <devan type: 1 = Pallet, 2 = Loose, 3 = Oil drums>, MaximumSKUCount,
   RateCollectionRateChargeCode, audit columns, DeletedFlag.

   INGSOL (OwnerID 19) already has 8 rows, added 15/12 as a copy of Biopak's set, which
   splits each container by SKU count (<= 30 and 999999). The rate card has no SKU limit,
   and INGSOL has no *30SKU rate codes: a container with 30 SKUs or fewer would pick
   DEVAN20L30SKU, find no INGSOL rate and charge nothing. So:
     4a  soft-delete INGSOL rows whose charge code is not in the INGSOL rate collection
     4b  if INGSOL has no rows left at all, copy FTA's rows (owner 6) for INGSOL's codes
     4c  jib unload: copy INGSOL's 20' loose row with the new devan type and DEVAN20J999SKU
   ===================================================================================== */

-- 4a
UPDATE dl
   SET DeletedFlag = 1,
       LastAmendedDateTime = @Now
FROM dbo.DevanLookup dl
WHERE dl.OwnerID = @INGSOLOwnerID
  AND dl.DeletedFlag = 0
  AND dl.RateCollectionRateChargeCode NOT IN (SELECT RateChargeCode FROM dbo.RateCollection
                                              WHERE RateCollectionDefnID = @DefnID AND DeletedFlag = 0);

-- Column copy lists for 4b / 4c. The devan type column is the 6th column of the table;
-- its name is printed below so you can check it in the dry run.
DECLARE @DevanTypeCol sysname =
    (SELECT name FROM (SELECT name, ROW_NUMBER() OVER (ORDER BY column_id) AS rn
                       FROM sys.columns WHERE object_id = OBJECT_ID('dbo.DevanLookup')) x
     WHERE rn = 6);
PRINT 'DevanLookup devan-type column taken as: [' + @DevanTypeCol + ']';

DECLARE @DLCols nvarchar(max), @DLSel nvarchar(max), @DLSql nvarchar(max);

SELECT @DLCols = STUFF((
        SELECT N',' + QUOTENAME(c.name)
        FROM sys.columns c
        WHERE c.object_id = OBJECT_ID('dbo.DevanLookup') AND c.is_identity = 0 AND c.is_computed = 0
        ORDER BY c.column_id
        FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, N'');

SELECT @DLSel = STUFF((
        SELECT N',' + CASE
                        WHEN c.name = 'OwnerID'                      THEN N'@INGSOLOwnerID'
                        WHEN c.name = 'RateCollectionRateChargeCode' THEN N'ISNULL(@CodeOverride, [RateCollectionRateChargeCode])'
                        WHEN c.name = @DevanTypeCol                  THEN N'ISNULL(@TypeOverride, ' + QUOTENAME(c.name) + N')'
                        WHEN c.name IN ('CreatedDateTime', 'LastAmendedDateTime') THEN N'@Now'
                        WHEN c.name IN ('CreatedMethod', 'LastAmendedMethod')     THEN N'''manual'''
                        ELSE QUOTENAME(c.name) END
        FROM sys.columns c
        WHERE c.object_id = OBJECT_ID('dbo.DevanLookup') AND c.is_identity = 0 AND c.is_computed = 0
        ORDER BY c.column_id
        FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, N'');

DECLARE @DLParams nvarchar(400) =
    N'@INGSOLOwnerID int, @FTAOwnerID int, @DefnID int, @Now datetime, @CodeOverride varchar(50), @TypeOverride int';

-- 4b
IF NOT EXISTS (SELECT 1 FROM dbo.DevanLookup WHERE OwnerID = @INGSOLOwnerID AND DeletedFlag = 0)
BEGIN
    SET @DLSql = N'INSERT INTO dbo.DevanLookup (' + @DLCols + N') SELECT ' + @DLSel +
                 N' FROM dbo.DevanLookup WHERE OwnerID = @FTAOwnerID AND DeletedFlag = 0' +
                 N' AND RateCollectionRateChargeCode IN (SELECT RateChargeCode FROM dbo.RateCollection' +
                 N' WHERE RateCollectionDefnID = @DefnID AND DeletedFlag = 0);';
    EXEC sp_executesql @DLSql, @DLParams,
         @INGSOLOwnerID, @FTAOwnerID, @DefnID, @Now, NULL, NULL;
END;

-- 4c
IF @JibDevanTypeID IS NULL
    PRINT '*** STEP 4c SKIPPED: create the jib devan type, then set @JibDevanTypeID at the top ***';
ELSE IF EXISTS (SELECT 1 FROM dbo.DevanLookup
                WHERE OwnerID = @INGSOLOwnerID AND RateCollectionRateChargeCode = 'DEVAN20J999SKU' AND DeletedFlag = 0)
    PRINT '*** STEP 4c SKIPPED: INGSOL already has a DEVAN20J999SKU row ***';
ELSE
BEGIN
    SET @DLSql = N'INSERT INTO dbo.DevanLookup (' + @DLCols + N') SELECT TOP (1) ' + @DLSel +
                 N' FROM dbo.DevanLookup WHERE OwnerID = @INGSOLOwnerID AND DeletedFlag = 0' +
                 N' AND RateCollectionRateChargeCode = ''DEVAN20L999SKU'' ORDER BY ID; SET @Rows = @@ROWCOUNT;';
    DECLARE @Rows int = 0;
    SET @DLParams = @DLParams + N', @Rows int OUTPUT';
    EXEC sp_executesql @DLSql, @DLParams,
         @INGSOLOwnerID, @FTAOwnerID, @DefnID, @Now, 'DEVAN20J999SKU', @JibDevanTypeID, @Rows OUTPUT;

    IF @Rows = 0
        THROW 50007, 'Jib row not added: INGSOL has no live DEVAN20L999SKU DevanLookup row to copy.', 1;
END;

/* =====================================================================================
   RESULT – review this before committing
   ===================================================================================== */
SELECT  m.CardLine,
        rc.ID            AS RateCollectionID,
        rc.RateChargeCode,
        rc.RateFunctionID,
        rf.PublicID      AS RateFunction,
        rc.Description,
        r.ID             AS RateCodeID,
        r.Basic,
        r.IncludedUnits,
        r.ApplyFuelLevy,
        tr.TableCharge,
        tr.TableBreak
FROM @Map m
JOIN dbo.RateCollection rc ON rc.ID = m.NewRCID
JOIN dbo.RateFunction   rf ON rf.ID = rc.RateFunctionID
JOIN dbo.RateCode       r  ON r.ID  = rc.RateCodeID
LEFT JOIN dbo.TableRate tr ON tr.RateID = r.ID
ORDER BY m.Seq;

-- DevanLookup for INGSOL, deleted rows included. Expect live rows: 20/40 Loose 999999,
-- 20/40 Pallet 999999 (+ 20 Jib if 4c ran), and the four *30SKU rows with DeletedFlag = 1.
SELECT * FROM dbo.DevanLookup WHERE OwnerID = @INGSOLOwnerID ORDER BY DeletedFlag, ID;

/* =====================================================================================
   COMMIT SWITCH – leave 0 for a dry run
   ===================================================================================== */
DECLARE @Commit bit = 0;

IF @Commit = 1
BEGIN
    COMMIT TRANSACTION;
    PRINT 'INGSOL rates COMMITTED.';
END
ELSE
BEGIN
    ROLLBACK TRANSACTION;
    PRINT 'DRY RUN – everything rolled back. Set @Commit = 1 to keep it.';
END;

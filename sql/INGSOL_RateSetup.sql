/* =====================================================================================
   Ingredient Solutions (INGSOL) – rate set-up
   Rate card: "Ingredient Solutions Australia - 061025.xlsx"
   Template:  FTA Food Solutions (RateCollectionDefnID 2, OwnerID 6)
   Target:    INGSOL            (RateCollectionDefnID 4, OwnerID 19)

   Single batch, single transaction:
     Step 1a  RateCollectionDefn  – INGSOL row (already exists: ID 4, so skipped)
     Step 1b  RateCollection      – copies the FTA rows the rate card needs, plus a new
                                    DEVAN20J999SKU row for the jib unload
     Step 2   RateCode / TableRate – for each row: REUSES an existing RateCode if one with
                                    exactly the same rate already exists (including one
                                    created earlier in this run), otherwise copies FTA's
                                    RateCode (+ TableRate) with the rate card value.
                                    RateCollection.RateCodeID is then pointed at it.
     Step 3   ContainerUnloadType – new "Jib Unload" type (reused if one already exists)
     Step 4   DevanLookup         – removes INGSOL's *30SKU rows (no SKU limit on this
                                    card) and adds the 20' jib row
     Step 5   Owner               – points INGSOL at RateCollectionDefn 4

   SAFETY: DRY RUN by default. It shows the result and then ROLLS BACK.
           Set @Commit = 1 (at the bottom) only once the output looks right.
   ===================================================================================== */

SET NOCOUNT ON;
SET XACT_ABORT ON;

USE [WarehouseBillingModule];

BEGIN TRANSACTION;

DECLARE @Now                     datetime = GETDATE();
DECLARE @CompanyID               int      = 19;
DECLARE @FTADefnID               int      = 2;
DECLARE @FTAOwnerID              int      = 6;     -- 06400 FTA FOOD SOLUTIONS PTY LTD
DECLARE @INGSOLOwnerID           int      = 19;    -- 07690 INGREDIENT SOLUTIONS AUSTRALIA PTY LTD

/* 1 = reuse a RateCode when an identical rate already exists. 0 = always create new ones. */
DECLARE @ReuseExistingRates      bit      = 1;

/* TableRate row to copy (TableBreak 9999, TableUnits 1) when an FTA RateCode has none of
   its own (only FTA's storage RateCode 50). 65 = FTA LOADIN_PAL.                         */
DECLARE @FallbackTableRateCodeID int      = 65;

/* Container unload types: 1 = Pallet, 2 = Loose, 3 = Oil drums. The jib type is created
   as a copy of the row below, with its description/code changed.                        */
DECLARE @UnloadTypeTable         sysname  = N'dbo.ContainerUnloadType';
DECLARE @UnloadTypeTemplateID    int      = 3;
DECLARE @JibDescription          nvarchar(100) = N'Jib Unload';
DECLARE @JibCode                 nvarchar(20)  = N'JIB';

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
OR COLUMNPROPERTY(OBJECT_ID('dbo.TableRate'),      'ID', 'IsIdentity') <> 1
OR COLUMNPROPERTY(OBJECT_ID('dbo.DevanLookup'),    'ID', 'IsIdentity') <> 1
    THROW 50002, 'An ID column is not IDENTITY. This script needs a change before it can run.', 1;

/* =====================================================================================
   Rate card -> template mapping
   TemplateRCID       = FTA RateCollection.ID to copy
   TemplateRateCodeID = FTA RateCode.ID to copy
   FunctionID         = NULL keeps the template's RateFunctionID
   Basic              = flat charge (per order / per container), rounded to 2dp
   All rate card values are rounded to 2 decimals (standard rounding, .005 rounds up).
   TableCharge        = per-unit charge for TableRate, rounded to 2dp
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
    NewRateCodeID       int            NULL,
    RateCodeAction      varchar(10)    NULL
);

INSERT INTO @Map (TemplateRCID, TemplateRateCodeID, ChargeCode, Description, FunctionID, Basic, TableCharge, CardLine)
VALUES
-- ---------------- INBOUND -----------------------------------------------------------------------------------
 ( 77, 74, 'MAN_RECEIPT',          'Manual Receipt',                         NULL, 18.15    , NULL    , 'A14 Inwards receipt processing fee'),
 ( 88, 70, 'RECEIPT_PRIORITY',     'Priority Receipt',                       NULL, 112.69   , NULL    , 'A121 Priority GRAs'),
 ( 74, 65, 'LOADIN_PAL',           'Inwards Pallet Unloading',               NULL, NULL     , 3.57    , 'A19 Inwards pallet unloading'),
 ( 47, 40, 'LOADIN_CTN',           'Inwards Carton Unloading',               NULL, NULL     , 1.45    , 'A20 Inwards carton unloading'),
 ( 48, 41, 'DEVAN20L999SKU',       'Container Unloading 20 Loose Drums',     NULL, 445.12   , NULL    , 'A26 Container unloading 20 (L)'),
 ( 49, 42, 'DEVAN20P999SKU',       'Container Unloading 20 Pallet',          NULL, 157.76   , NULL    , 'A27 Container unloading 20 (P)'),
 ( 48, 41, 'DEVAN20J999SKU',       'Container Unloading 20 Jib Bulk Bags',   NULL, 219.75   , NULL    , 'A28 Container unloading 20 (#S) jib  ** NEW CODE **'),
 ( 50, 43, 'DEVAN40L999SKU',       'Container Unloading 40 Loose',           NULL, 557.81   , NULL    , 'A32 Container unloading 40 (L)'),
 ( 51, 44, 'DEVAN40P999SKU',       'Container Unloading 40 Pallet',          NULL, 332.43   , NULL    , 'A33 Container unloading 40 (P)'),
 ( 52, 78, 'WRAPIN_PAL',           'Inwards Pallet Wrapping',                NULL, NULL     , 4.78    , 'A36 Inwards pallet wrapping'),
 ( 53, 45, 'PUTAWAY_PAL',          'Putaway Pallet',                         NULL, NULL     , 3.57    , 'A40 Put away pallet'),
 ( 54, 46, 'PUTAWAY_CTN',          'Putaway Carton',                         NULL, NULL     , 0.97    , 'A41 Put away carton'),
 ( 56, 48, 'PAL_ISSUE',            'Pallet Issue',                           NULL, NULL     , 1.82    , 'A48 Pallet issue fee'),
 ( 55, 47, 'CONLIFT',              'Container Lift',                         NULL, NULL     , 50.71   , 'A49 Container lift charge (+ fuel levy)'),
-- ---------------- STORAGE (TemplateRateCodeID 50 = FTA STG_PAL_120_120_180) --------------------------------
 -- RateCode.RateCode is varchar(20): charge codes here must be 20 characters or fewer.
 ( 57, 50, 'STG_PAL_120_120_180',  'Storage 1.2 x 1.2 x 1.8 Dry <1000Kg',    NULL, NULL     , 4.59    , 'A53 Storage per pallet (dry)'),
 ( 58, 50, 'STG_PAL_TC_120_180',   'Storage TC 1.2 x 1.2 x 1.8 <1000Kg',     NULL, NULL     , 6.22    , 'A56 Storage per pallet (TC)'),
 ( 57, 50, 'STG_PAL_DG_120_180',   'Storage DG 1.2 x 1.2 x 1.8 <1000Kg',     NULL, NULL     , 5.65    , 'A78 Storage per pallet (DG)'),
 ( 60, 52, 'PALHIRE_CHEPLOS',      'Pallet Hire Chep/Loscam',                NULL, NULL     , 1.23    , 'A80 Pallet hire'),
 ( 90, 71, 'PALHIRE_PLASTIC',      'Pallet Hire Plastic',                    NULL, NULL     , 3.42    , 'A81 Pallet hire (plastic)'),
-- ---------------- ORDER FULFILMENT --------------------------------------------------------------------------
 ( 63, 55, 'ORDER_MAN',            'Manual Order',                           NULL, 9.63     , NULL    , 'A85 Order processing fee'),   -- FTA row 63 points at RateCode 56 (Priority) - wrong; use 55
 ( 62, 81, 'ORDER_EDI',            'EDI Order',                              NULL, 4.78     , NULL    , 'A86 EDI order processing fee'),
 ( 75, 56, 'ORDER_PRIORITY',       'Priority Order',                         NULL, 28.18    , NULL    , 'A88 Priority order fee'),
 ( 64, 57, 'PICK_PAL',             'Full Pallet Pick',                       NULL, NULL     , 3.57    , 'A89 Full pallet pick'),
 ( 66, 58, 'PICK_CTN',             'Carton Pick',                            NULL, NULL     , 0.97    , 'A91 Inner/unit pick'),
 ( 67, 59, 'WRAPOUT_PAL',          'Outwards Pallet Wrapping',               NULL, NULL     , 4.78    , 'A96 Outwards pallet wrapping'),
 ( 68, 60, 'LABELOUT',             'Outwards Labelling',                     NULL, NULL     , 0.42    , 'A99 Outwards labeling'),
-- ---------------- DESPATCH ----------------------------------------------------------------------------------
 ( 69, 61, 'LOADOUT_PAL',          'Truckload Pallet',                       NULL, NULL     , 3.57    , 'A101 Truckload pallet'),
 ( 70, 62, 'LOADOUT_CTN',          'Truckload Carton',                       NULL, NULL     , 0.97    , 'A103 Truckload carton'),
 ( 71, 63, 'CONNOTE_MAN',          '3rd Party Connote',                      NULL, NULL     , 9.08    , 'A109 3rd party con note preparation'),
 -- PAL_DELAY is billed per pallet per DAY (OrderDataHolder qty = PalletHireDelayDays). The card is per WEEK,
 -- so 1.21389 / 7 = 0.17341 -> 0.17. FTA did the same: its TableRate is 0.1350 (= 0.945 / 7).
 ( 72, 64, 'PAL_DELAY',            'Delay Pallet',                           NULL, NULL     , 0.17    , 'A110 Delay pallet charge ($1.21389/wk = /7 per day = 0.17)'),
-- ---------------- VALUE ADDED -------------------------------------------------------------------------------
 ( 83, 76, 'STRAPOUT_PAL',         'Strap out Pallet',                       NULL, NULL     , 6.70    , 'A124 Pallet strapping'),
 ( 84, 68, 'CAPOUT_PAL',           'Pallet cap Outbound',                    NULL, NULL     , 1.13    , 'A125 Pallet capping'),
 (101, 92, 'PAL_PLAS_PURCH',       'Plastic Pallet purchase',                NULL, NULL     , 32.76   , 'A127 Plastic pallet purchase (2nd hand)');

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
   STEP 2 – RateCode + TableRate, reusing identical rates
   A RateCode is reused when it is live, has no pending change (DateOfChange NULL) and
   matches exactly: RateType, MinimumCharge, Basic, IncludedUnits, ApplyFuelLevy, and
     - flat rates:     no TableRate rows
     - per-unit rates: exactly one live TableRate row with the same TableBreak,
                       TableUnits and TableCharge
   and it is for the same kind of charge, i.e. either
     - another client's RateCode already used for the SAME RateFunction, or
     - a RateCode used only by INGSOL (created earlier in this run), so e.g.
       LOADIN_PAL / PUTAWAY_PAL / PICK_PAL / LOADOUT_PAL ($3.57) share one.
   Another client's code for a different charge is never borrowed just because the
   amount matches (e.g. FTA's PALCAP 0.42 is not used for INGSOL's labelling).
   One with the same RateCode name is preferred.
   ===================================================================================== */
DECLARE @Seq int = 0, @Code varchar(50), @Desc varchar(100), @TplRateCodeID int,
        @Basic decimal(18,5), @TableCharge decimal(18,5), @NewRCID int,
        @RateType int, @MinCharge decimal(18,5), @BasicVal decimal(18,5), @Incl int, @Fuel int,
        @SrcRateCodeID int, @SrcTableRateID int, @TBreak int, @TUnits int,
        @RateCodeID int, @Cnt int, @Msg nvarchar(400), @FunctionID int;

WHILE 1 = 1
BEGIN
    SELECT TOP (1) @Seq = Seq, @Code = ChargeCode, @Desc = Description, @TplRateCodeID = TemplateRateCodeID,
                   @Basic = Basic, @TableCharge = TableCharge, @NewRCID = NewRCID
    FROM @Map WHERE Seq > @Seq ORDER BY Seq;
    IF @@ROWCOUNT = 0 BREAK;

    SELECT @RateType  = RateType,
           @MinCharge = MinimumCharge,
           @Incl      = IncludedUnits,
           @Fuel      = ApplyFuelLevy,
           @BasicVal  = CASE WHEN @Basic IS NULL THEN Basic ELSE ROUND(@Basic, 2) END
    FROM dbo.RateCode WHERE ID = @TplRateCodeID;

    /* per-unit: find the TableRate row to copy */
    SELECT @SrcTableRateID = NULL, @TBreak = NULL, @TUnits = NULL;
    IF @TableCharge IS NOT NULL
    BEGIN
        SET @TableCharge   = ROUND(@TableCharge, 2);
        SET @SrcRateCodeID = @TplRateCodeID;
        SELECT @Cnt = COUNT(*) FROM dbo.TableRate WHERE RateID = @SrcRateCodeID AND DeletedFlag = 0;
        IF @Cnt = 0
        BEGIN
            SET @SrcRateCodeID = @FallbackTableRateCodeID;
            SELECT @Cnt = COUNT(*) FROM dbo.TableRate WHERE RateID = @SrcRateCodeID AND DeletedFlag = 0;
        END;
        IF @Cnt <> 1
        BEGIN
            SET @Msg = N'TableRate template for ' + @Code + N' has ' + CAST(@Cnt AS nvarchar(10)) + N' rows; expected 1.';
            THROW 50005, @Msg, 1;
        END;
        SELECT @SrcTableRateID = ID, @TBreak = TableBreak, @TUnits = TableUnits
        FROM dbo.TableRate WHERE RateID = @SrcRateCodeID AND DeletedFlag = 0;
    END;

    /* reuse? */
    SET @RateCodeID = NULL;
    SELECT @FunctionID = RateFunctionID FROM dbo.RateCollection WHERE ID = @NewRCID;
    IF @ReuseExistingRates = 1
        SELECT TOP (1) @RateCodeID = r.ID
        FROM dbo.RateCode r
        WHERE r.DeletedFlag = 0
          AND r.DateOfChange IS NULL
          AND r.RateType      = @RateType
          AND r.MinimumCharge = @MinCharge
          AND r.Basic         = @BasicVal
          AND r.IncludedUnits = @Incl
          AND r.ApplyFuelLevy = @Fuel
          AND (   (@TableCharge IS NULL
                   AND NOT EXISTS (SELECT 1 FROM dbo.TableRate t WHERE t.RateID = r.ID AND t.DeletedFlag = 0))
               OR (@TableCharge IS NOT NULL
                   AND (SELECT COUNT(*) FROM dbo.TableRate t WHERE t.RateID = r.ID AND t.DeletedFlag = 0) = 1
                   AND EXISTS (SELECT 1 FROM dbo.TableRate t
                               WHERE t.RateID = r.ID AND t.DeletedFlag = 0 AND t.DateOfChange IS NULL
                                 AND t.TableCharge = @TableCharge
                                 AND t.TableBreak  = @TBreak
                                 AND t.TableUnits  = @TUnits)))
          AND (   EXISTS (SELECT 1 FROM dbo.RateCollection x
                          WHERE x.RateCodeID = r.ID AND x.DeletedFlag = 0 AND x.RateFunctionID = @FunctionID)
               OR (    EXISTS (SELECT 1 FROM dbo.RateCollection x
                               WHERE x.RateCodeID = r.ID AND x.DeletedFlag = 0 AND x.RateCollectionDefnID = @DefnID)
                   AND NOT EXISTS (SELECT 1 FROM dbo.RateCollection x
                                   WHERE x.RateCodeID = r.ID AND x.DeletedFlag = 0 AND x.RateCollectionDefnID <> @DefnID)))
        ORDER BY CASE WHEN r.RateCode = @Code THEN 0 ELSE 1 END, r.ID;

    IF @RateCodeID IS NOT NULL
        UPDATE @Map SET RateCodeAction = 'reused' WHERE Seq = @Seq;
    ELSE
    BEGIN
        INSERT INTO dbo.RateCode
              (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits,
               NewMinimumCharge, NewBasic, NewIncludedUnits,
               CreatedDateTime, CreatedMethod, CreatedUserID,
               LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID,
               DeletedFlag, DateOfChange, ApplyFuelLevy)
        SELECT @Code, @Desc, RateType, MinimumCharge, @BasicVal,
               IncludedUnits,                  -- devan 99999 (no limit), per-order 1, per-unit 0
               NewMinimumCharge, NewBasic, NewIncludedUnits,
               @Now, 'manual', CreatedUserID,
               @Now, 'manual', LastAmendedUserID,
               0, NULL, ApplyFuelLevy          -- CONLIFT keeps ApplyFuelLevy = 1
        FROM dbo.RateCode WHERE ID = @TplRateCodeID;

        SET @RateCodeID = SCOPE_IDENTITY();

        IF @TableCharge IS NOT NULL
            INSERT INTO dbo.TableRate
                  (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge,
                   CreatedDateTime, CreatedMethod, CreatedUserID,
                   LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID,
                   DeletedFlag, DateOfChange)
            SELECT @RateCodeID, TableBreak, TableUnits, @TableCharge, 0,
                   @Now, 'manual', CreatedUserID,
                   @Now, 'manual', LastAmendedUserID,
                   0, NULL
            FROM dbo.TableRate WHERE ID = @SrcTableRateID;

        UPDATE @Map SET RateCodeAction = 'created' WHERE Seq = @Seq;
    END;

    UPDATE @Map SET NewRateCodeID = @RateCodeID WHERE Seq = @Seq;

    UPDATE dbo.RateCollection
       SET RateCodeID = @RateCodeID, LastAmendedDateTime = @Now
     WHERE ID = @NewRCID;
END;

/* =====================================================================================
   STEP 3 – ContainerUnloadType: "Jib Unload"
   Reuses a live type whose text already mentions "jib". Otherwise copies type 3 (Oil
   drums), putting @JibDescription in description/name columns and @JibCode in code /
   PublicID columns. The table's columns are read from sys.columns. Check the new row in
   the dry-run output.
   ===================================================================================== */
DECLARE @JibDevanTypeID int = NULL, @UTObj int = OBJECT_ID(@UnloadTypeTable),
        @UTSql nvarchar(max), @UTWhere nvarchar(max), @UTCols nvarchar(max), @UTSel nvarchar(max),
        @UTDel nvarchar(100) = N'';

IF @UTObj IS NULL
BEGIN
    SET @Msg = N'Table ' + @UnloadTypeTable + N' not found. Set @UnloadTypeTable at the top.';
    THROW 50010, @Msg, 1;
END;

IF COL_LENGTH(@UnloadTypeTable, 'DeletedFlag') IS NOT NULL
    SET @UTDel = N' AND DeletedFlag = 0';

/* already there? */
SELECT @UTWhere = STUFF((
        SELECT N' OR ' + QUOTENAME(c.name) + N' LIKE ''%jib%'''
        FROM sys.columns c JOIN sys.types ty ON ty.user_type_id = c.user_type_id
        WHERE c.object_id = @UTObj AND ty.name IN ('varchar', 'nvarchar', 'char', 'nchar')
          AND c.name NOT IN ('CreatedMethod', 'LastAmendedMethod')
        FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 4, N'');

IF @UTWhere IS NOT NULL
BEGIN
    SET @UTSql = N'SELECT TOP (1) @id = ID FROM ' + @UnloadTypeTable + N' WHERE (' + @UTWhere + N')' + @UTDel + N' ORDER BY ID;';
    EXEC sp_executesql @UTSql, N'@id int OUTPUT', @JibDevanTypeID OUTPUT;
END;

IF @JibDevanTypeID IS NULL
BEGIN
    DECLARE @UTIdentity bit = CASE WHEN COLUMNPROPERTY(@UTObj, 'ID', 'IsIdentity') = 1 THEN 1 ELSE 0 END;

    SELECT @UTCols = STUFF((
            SELECT N',' + QUOTENAME(c.name)
            FROM sys.columns c
            WHERE c.object_id = @UTObj AND c.is_computed = 0 AND NOT (c.name = 'ID' AND @UTIdentity = 1)
            ORDER BY c.column_id
            FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, N'');

    SELECT @UTSel = STUFF((
            SELECT N',' +
                   CASE
                     WHEN c.name = 'ID'                                         THEN N'(SELECT MAX(ID) + 1 FROM ' + @UnloadTypeTable + N')'
                     WHEN c.name = 'SortOrder'                                  THEN N'(SELECT MAX(SortOrder) + 1 FROM ' + @UnloadTypeTable + N')'
                     WHEN c.name IN ('CreatedDateTime', 'LastAmendedDateTime')  THEN N'@Now'
                     WHEN c.name IN ('CreatedMethod', 'LastAmendedMethod')      THEN N'''manual'''
                     WHEN ty.name IN ('varchar', 'nvarchar', 'char', 'nchar')
                      AND (c.name LIKE '%Desc%' OR c.name LIKE '%Name%')       THEN N'LEFT(@JibDescription, ' + CAST(CASE WHEN c.max_length = -1 THEN 4000 WHEN ty.name LIKE 'n%' THEN c.max_length / 2 ELSE c.max_length END AS nvarchar(10)) + N')'
                     WHEN ty.name IN ('varchar', 'nvarchar', 'char', 'nchar')
                      AND (c.name LIKE '%Code%' OR c.name LIKE '%PublicID%')   THEN N'LEFT(@JibCode, ' + CAST(CASE WHEN c.max_length = -1 THEN 4000 WHEN ty.name LIKE 'n%' THEN c.max_length / 2 ELSE c.max_length END AS nvarchar(10)) + N')'
                     ELSE QUOTENAME(c.name)
                   END
            FROM sys.columns c JOIN sys.types ty ON ty.user_type_id = c.user_type_id
            WHERE c.object_id = @UTObj AND c.is_computed = 0 AND NOT (c.name = 'ID' AND @UTIdentity = 1)
            ORDER BY c.column_id
            FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 1, N'');

    SET @UTSql = N'INSERT INTO ' + @UnloadTypeTable + N' (' + @UTCols + N') SELECT ' + @UTSel +
                 N' FROM ' + @UnloadTypeTable + N' WHERE ID = @TemplateID; ' +
                 CASE WHEN @UTIdentity = 1 THEN N'SET @id = SCOPE_IDENTITY();'
                      ELSE N'SELECT @id = MAX(ID) FROM ' + @UnloadTypeTable + N';' END;

    EXEC sp_executesql @UTSql,
         N'@TemplateID int, @Now datetime, @JibDescription nvarchar(100), @JibCode nvarchar(20), @id int OUTPUT',
         @UnloadTypeTemplateID, @Now, @JibDescription, @JibCode, @JibDevanTypeID OUTPUT;

    IF @JibDevanTypeID IS NULL
        THROW 50011, 'Jib unload type was not created (template unload type row not found?).', 1;

    PRINT 'Created ContainerUnloadType ID ' + CAST(@JibDevanTypeID AS varchar(10)) + ' for the jib unload.';
END
ELSE
    PRINT 'Reusing existing ContainerUnloadType ID ' + CAST(@JibDevanTypeID AS varchar(10)) + ' for the jib unload.';

/* =====================================================================================
   STEP 4 – DevanLookup
   INGSOL (OwnerID 19) has 8 rows added 15/12 as a copy of Biopak's set, split by SKU
   count (<= 30 and 999999). The card has no SKU limit and INGSOL has no *30SKU rate
   codes, so a container with 30 SKUs or fewer would pick DEVAN20L30SKU and charge nothing.
     4a  soft-delete INGSOL rows whose charge code isn't in the INGSOL rate collection
     4b  if INGSOL has no live rows at all, copy FTA's rows for INGSOL's codes
     4c  add the 20' jib row: copy of INGSOL's 20' loose row with the jib unload type
   ===================================================================================== */

-- 4a
UPDATE dl
   SET DeletedFlag = 1,
       LastAmendedDateTime = @Now,
       LastAmendedMethod   = 'manual'
FROM dbo.DevanLookup dl
WHERE dl.OwnerID = @INGSOLOwnerID
  AND dl.DeletedFlag = 0
  AND dl.RateCollectionRateChargeCode NOT IN (SELECT RateChargeCode FROM dbo.RateCollection
                                              WHERE RateCollectionDefnID = @DefnID AND DeletedFlag = 0);

-- 4b
IF NOT EXISTS (SELECT 1 FROM dbo.DevanLookup WHERE OwnerID = @INGSOLOwnerID AND DeletedFlag = 0)
    INSERT INTO dbo.DevanLookup
          (CompanyID, OwnerID, SiteID, ContainerSizeID, ContainerUnloadTypeID, MaximumSKUCount,
           RateCollectionRateChargeCode,
           CreatedDateTime, CreatedMethod, CreatedUserID,
           LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
    SELECT CompanyID, @INGSOLOwnerID, SiteID, ContainerSizeID, ContainerUnloadTypeID, MaximumSKUCount,
           RateCollectionRateChargeCode,
           @Now, 'manual', CreatedUserID,
           @Now, 'manual', LastAmendedUserID, 0
    FROM dbo.DevanLookup
    WHERE OwnerID = @FTAOwnerID AND DeletedFlag = 0
      AND RateCollectionRateChargeCode IN (SELECT RateChargeCode FROM dbo.RateCollection
                                           WHERE RateCollectionDefnID = @DefnID AND DeletedFlag = 0);

-- 4c
IF NOT EXISTS (SELECT 1 FROM dbo.DevanLookup
               WHERE OwnerID = @INGSOLOwnerID AND RateCollectionRateChargeCode = 'DEVAN20J999SKU' AND DeletedFlag = 0)
BEGIN
    INSERT INTO dbo.DevanLookup
          (CompanyID, OwnerID, SiteID, ContainerSizeID, ContainerUnloadTypeID, MaximumSKUCount,
           RateCollectionRateChargeCode,
           CreatedDateTime, CreatedMethod, CreatedUserID,
           LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
    SELECT TOP (1) CompanyID, OwnerID, SiteID, ContainerSizeID, @JibDevanTypeID, MaximumSKUCount,
           'DEVAN20J999SKU',
           @Now, 'manual', CreatedUserID,
           @Now, 'manual', LastAmendedUserID, 0
    FROM dbo.DevanLookup
    WHERE OwnerID = @INGSOLOwnerID AND DeletedFlag = 0
      AND RateCollectionRateChargeCode = 'DEVAN20L999SKU'
    ORDER BY ID;

    IF @@ROWCOUNT = 0
        THROW 50007, 'Jib row not added: INGSOL has no live DEVAN20L999SKU DevanLookup row to copy.', 1;
END;

/* =====================================================================================
   STEP 5 – Owner: INGSOL currently has CurrentRateCollectionDefnID = 0 and
   NewRateCollectionDefnID = 0, i.e. no rates. Point both at INGSOL's collection (as FTA
   has 2 / 2). Processing rules and fuel levy are NOT changed (see notes).
   ===================================================================================== */
SELECT 'Owner BEFORE' AS Info, ID, Name, CurrentRateCollectionDefnID, NewRateCollectionDefnID, DateOfChange,
       CurrentProcessingRuleDefnID, NewProcessingRuleDefnID, FuelLevyDefnID, Active
FROM dbo.Owner WHERE ID = @INGSOLOwnerID;

UPDATE dbo.Owner
   SET CurrentRateCollectionDefnID = @DefnID,
       NewRateCollectionDefnID     = @DefnID,
       LastAmendedDateTime         = @Now
 WHERE ID = @INGSOLOwnerID
   AND (ISNULL(CurrentRateCollectionDefnID, 0) <> @DefnID OR ISNULL(NewRateCollectionDefnID, 0) <> @DefnID);

/* =====================================================================================
   RESULT – review this before committing
   ===================================================================================== */
SELECT  m.CardLine,
        rc.ID             AS RateCollectionID,
        rc.RateChargeCode,
        rf.PublicID       AS RateFunction,
        rc.Description,
        m.RateCodeAction,
        r.ID              AS RateCodeID,
        r.RateCode        AS RateCodeName,
        r.Basic,
        r.IncludedUnits,
        r.ApplyFuelLevy,
        tr.TableBreak,
        tr.TableUnits,
        tr.TableCharge,
        (SELECT COUNT(*) FROM dbo.RateCollection x WHERE x.RateCodeID = r.ID AND x.DeletedFlag = 0) AS RateCollectionRowsUsingThisRateCode
FROM @Map m
JOIN dbo.RateCollection rc ON rc.ID = m.NewRCID
JOIN dbo.RateFunction   rf ON rf.ID = rc.RateFunctionID
JOIN dbo.RateCode       r  ON r.ID  = rc.RateCodeID
LEFT JOIN dbo.TableRate tr ON tr.RateID = r.ID AND tr.DeletedFlag = 0
ORDER BY m.Seq;

SET @UTSql = N'SELECT * FROM ' + @UnloadTypeTable + N' ORDER BY ID;';
EXEC sp_executesql @UTSql;

-- Expect live: 20/40 Loose 999999, 20/40 Pallet 999999, 20 Jib 999999.
-- Expect DeletedFlag = 1: the four *30SKU rows.
SELECT dl.*, ct.Info
FROM dbo.DevanLookup dl
CROSS APPLY (SELECT CASE WHEN dl.DeletedFlag = 1 THEN 'deleted by this script' ELSE '' END AS Info) ct
WHERE dl.OwnerID = @INGSOLOwnerID
ORDER BY dl.DeletedFlag, dl.ContainerSizeID, dl.ContainerUnloadTypeID;

SELECT 'Owner AFTER' AS Info, ID, Name, CurrentRateCollectionDefnID, NewRateCollectionDefnID, DateOfChange,
       CurrentProcessingRuleDefnID, NewProcessingRuleDefnID, FuelLevyDefnID, Active
FROM dbo.Owner WHERE ID = @INGSOLOwnerID;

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

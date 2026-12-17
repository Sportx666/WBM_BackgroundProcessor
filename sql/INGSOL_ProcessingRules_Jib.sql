/* =====================================================================================
   Ingredient Solutions (INGSOL) – processing rules, jib unload type, owner set-up

   Neither existing ProcessingRuleDefn fits the rate card, so INGSOL gets its own:
     - STD (1) has no Pallet Issue step, and INGSOL's card charges pallet issue ($1.82).
     - FTA (2) has Pallet Issue, but also charges caps and liners on every pallet
       in and out, strapping on every pallet out, and plastic pallet issue. INGSOL's card
       has inwards/outwards strapping and capping as N/A and no liners.
     - Both have steps INGSOL has no rate for (returns, heavy lift, invoice enclosed,
       handle out, order minimum). Those would find no INGSOL rate and add a "Not Found" line,
       so they're left out rather than kept as dead steps.
   The INGSOL rules are copies of FTA's rows (same ProcessID, SortOrder, RateFunctionID)
   for only the steps INGSOL has rates for.

   Run AFTER the rate inserts. Ends with ROLLBACK: swap to COMMIT once the check is right.
   ===================================================================================== */

SET XACT_ABORT ON;   -- any error stops the script and rolls everything back

USE [WarehouseBillingModule];

BEGIN TRANSACTION;

DECLARE @Now           datetime = GETDATE();
DECLARE @RateDefnID    int      = 4;    -- RateCollectionDefn INGSOL
DECLARE @ProcDefnID    int;
DECLARE @JibTypeID     int;

IF EXISTS (SELECT 1 FROM dbo.ProcessingRuleDefn WHERE CompanyID = 19 AND PublicID = 'INGSOL' AND DeletedFlag = 0)
    THROW 50001, 'ProcessingRuleDefn INGSOL already exists. Has this already been run?', 1;
IF EXISTS (SELECT 1 FROM dbo.ContainerUnLoadType WHERE PublicID = 'J' AND DeletedFlag = 0)
    THROW 50002, 'ContainerUnLoadType J already exists. Has this already been run?', 1;

/* -------------------------------------------------------------------------------------
   1. Jib unload type  (1 = P Palletised, 2 = L Loose, 3 = C Oil Drums)
      IsLoose = 1: bulk bags come in loose, not on pallets.
      PublicID must equal the UNLOAD_TYPE Paperless records for a jib unload.
      ReceiptDataHolder.SetConUnLoadType currently turns A,D-K,M,S (J included) into "L"
      before the lookup, so the code needs changing too, or a jib container is charged
      as 20' loose ($445.12).
   ------------------------------------------------------------------------------------- */
IF COLUMNPROPERTY(OBJECT_ID('dbo.ContainerUnLoadType'), 'ID', 'IsIdentity') = 1
BEGIN
    INSERT INTO dbo.ContainerUnLoadType (PublicID, Description, IsLoose, SortOrder, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
    VALUES ('J', 'Jib Unload', 1, 4, @Now, 0, 1, @Now, 0, 1, 0);
    SET @JibTypeID = SCOPE_IDENTITY();
END
ELSE
BEGIN
    SET @JibTypeID = (SELECT MAX(ID) + 1 FROM dbo.ContainerUnLoadType);
    INSERT INTO dbo.ContainerUnLoadType (ID, PublicID, Description, IsLoose, SortOrder, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
    VALUES (@JibTypeID, 'J', 'Jib Unload', 1, 4, @Now, 0, 1, @Now, 0, 1, 0);
END;

/* -------------------------------------------------------------------------------------
   2. DevanLookup: 20' container, jib unload, no SKU limit -> DEVAN20J999SKU
      (same as INGSOL's DEVAN20L999SKU row 30, with the jib type)
   ------------------------------------------------------------------------------------- */
INSERT INTO dbo.DevanLookup (CompanyID, OwnerID, SiteID, ContainerSizeID, ContainerUnloadTypeID, MaximumSKUCount, RateCollectionRateChargeCode, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
VALUES (19, 19, 1, 20, @JibTypeID, 999999, 'DEVAN20J999SKU', @Now, 'manual', 1, @Now, 'manual', 1, 0);

/* -------------------------------------------------------------------------------------
   3. ProcessingRuleDefn INGSOL
   ------------------------------------------------------------------------------------- */
INSERT INTO dbo.ProcessingRuleDefn (CompanyID, PublicID, Description, SortOrder, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
VALUES (19, 'INGSOL', 'Ingredient Solutions', 3, @Now, 0, 1, @Now, 0, 1, 0);
SET @ProcDefnID = SCOPE_IDENTITY();

/* -------------------------------------------------------------------------------------
   4. ProcessingRule rows (copies of FTA's rows; FTA row ID in the comment)
      Columns: CompanyID, SiteID, ProcessingRuleDefnID, ProcessCategoryID (2 = receipt,
      3 = order), ProcessID, SortOrder, RateFunctionID
   ------------------------------------------------------------------------------------- */
INSERT INTO dbo.ProcessingRule (CompanyID, SiteID, ProcessingRuleDefnID, ProcessCategoryID, ProcessID, SortOrder, RateFunctionID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
VALUES
-- Receipts ----------------------------------------------------------------------------------------------
 (19, 1, @ProcDefnID, 2,  3,  3, 23, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 31  REC_STD_MAN     -> RECEIPT_MAN $18.15
 (19, 1, @ProcDefnID, 2,  5,  5, 24, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 33  REC_PRIORITY    -> RECEIPT_PRIORITY $112.69
 (19, 1, @ProcDefnID, 2,  6,  6, 29, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 34  REC_CONLIFT     -> CONLIFT $50.71 + fuel levy
 (19, 1, @ProcDefnID, 2,  7,  7,  0, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 35  REC_DEVANLOOSE  -> DevanLookup (20/40 loose, 20 jib)
 (19, 1, @ProcDefnID, 2,  9,  9, 25, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 37  REC_WRAPIN      -> WRAPIN_PAL $4.78
 (19, 1, @ProcDefnID, 2, 10, 10, 42, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 38  REC_DEVANPALLET -> DEVAN20P / DEVAN40P
 (19, 1, @ProcDefnID, 2, 11, 11,  0, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 39  REC_LOADIN      -> LOADIN_PAL / LOADIN_CTN
 (19, 1, @ProcDefnID, 2, 13, 13,  0, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 41  REC_PUTAWAY     -> PUTAWAY_PAL / PUTAWAY_CTN
 (19, 1, @ProcDefnID, 2, 28, 14, 30, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 42  Pallet issue    -> PAL_ISSUE $1.82
-- Orders ------------------------------------------------------------------------------------------------
 (19, 1, @ProcDefnID, 3, 15, 19, 20, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 47  ORD_MAN         -> ORDER_MAN $9.63
 (19, 1, @ProcDefnID, 3, 16, 20, 19, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 48  ORD_EDI         -> ORDER_EDI $4.78
 (19, 1, @ProcDefnID, 3, 17, 21, 21, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 49  ORD_PRIORITY    -> ORDER_PRIORITY $28.18
 (19, 1, @ProcDefnID, 3, 19, 23,  0, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 51  ORD_PICK        -> PICK_PAL / PICK_CTN
 (19, 1, @ProcDefnID, 3, 20, 24, 26, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 52  ORD_WRAPOUT_PAL -> WRAPOUT_PAL $4.78
 (19, 1, @ProcDefnID, 3, 21, 25, 35, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 53  ORD_CONLABEL    -> LABELOUT $0.42
 (19, 1, @ProcDefnID, 3, 23, 27,  0, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 55  ORD_LOADOUT     -> LOADOUT_PAL / LOADOUT_CTN
 (19, 1, @ProcDefnID, 3, 24, 28, 36, @Now, 'manual', 0, @Now, 'manual', 0, 0),  -- FTA 56  ORD_CONNOTE     -> CONNOTE_MAN $9.08
 (19, 1, @ProcDefnID, 3, 25, 37, 37, @Now, 'manual', 0, @Now, 'manual', 0, 0);  -- FTA 57  PALHIRE_DELAY   -> PAL_DELAY $0.17/day

/* OPTIONAL – strapping and capping on EVERY outbound pallet, as FTA does. The rate card
   has "Outwards pallet strapping/capping: N/A" and lists $6.70 / $1.13 under Value Added
   Services (on request), so they're left out. Uncomment only if that changes.
   Strapping has no processing step: OrderDataHolder has no case 34 (FTA's row 58 does
   nothing). Strapping is only charged through the STRAP_OUT_EXTRA custom option.
INSERT INTO dbo.ProcessingRule (CompanyID, SiteID, ProcessingRuleDefnID, ProcessCategoryID, ProcessID, SortOrder, RateFunctionID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag)
VALUES
 (19, 1, @ProcDefnID, 3, 35, 39, 52, @Now, 'manual', 0, @Now, 'manual', 0, 0);  -- FTA 59  Cap out         -> CAPOUT_PAL $1.13
*/

/* -------------------------------------------------------------------------------------
   5. Owner 19: point at INGSOL's rates and processing rules (rates are 0/0 and
      processing rules are 1/1 = STD today)
   ------------------------------------------------------------------------------------- */
UPDATE dbo.Owner
   SET CurrentRateCollectionDefnID = @RateDefnID,
       NewRateCollectionDefnID     = @RateDefnID,
       CurrentProcessingRuleDefnID = @ProcDefnID,
       NewProcessingRuleDefnID     = @ProcDefnID,
       LastAmendedDateTime         = @Now
 WHERE ID = 19;

/* -------------------------------------------------------------------------------------
   Check
   ------------------------------------------------------------------------------------- */
SELECT * FROM dbo.ContainerUnLoadType ORDER BY ID;

SELECT * FROM dbo.DevanLookup WHERE OwnerID = 19 ORDER BY DeletedFlag, ContainerSizeID, ContainerUnloadTypeID;

SELECT pr.ProcessCategoryID, pr.ProcessID, pr.SortOrder, pr.RateFunctionID, rf.PublicID AS RateFunction,
       rc.RateChargeCode AS INGSOLRate
FROM dbo.ProcessingRule pr
LEFT JOIN dbo.RateFunction rf   ON rf.ID = pr.RateFunctionID
LEFT JOIN dbo.RateCollection rc ON rc.RateFunctionID = pr.RateFunctionID AND rc.RateCollectionDefnID = @RateDefnID AND rc.DeletedFlag = 0
WHERE pr.ProcessingRuleDefnID = @ProcDefnID
ORDER BY pr.ProcessCategoryID, pr.SortOrder;

SELECT ID, Name, CurrentRateCollectionDefnID, NewRateCollectionDefnID, CurrentProcessingRuleDefnID, NewProcessingRuleDefnID, FuelLevyDefnID
FROM dbo.Owner WHERE ID = 19;

ROLLBACK TRANSACTION;   -- change to COMMIT TRANSACTION once the check looks right

SET XACT_ABORT ON;   -- any error stops the script and rolls everything back

USE [WarehouseBillingModule];

BEGIN TRANSACTION;

DECLARE @Now datetime = GETDATE();
DECLARE @DefnID int = 4;      -- INGSOL
DECLARE @RateCodeID int;

IF EXISTS (SELECT 1 FROM dbo.RateCollection WHERE RateCollectionDefnID = @DefnID AND DeletedFlag = 0)
    THROW 50001, 'Ingredient Solutions already has rates (RateCollectionDefnID 4). Nothing was changed.', 1;

-- 1. Inwards receipt processing fee: MAN_RECEIPT, $18.15 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('MAN_RECEIPT', 'Manual Receipt', 2, 0.00, 18.15, 1, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'MAN_RECEIPT', 23, @RateCodeID, 'Manual Receipt', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 2. Priority GRAs: RECEIPT_PRIORITY, $112.69 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('RECEIPT_PRIORITY', 'Priority Receipt', 2, 0.00, 112.69, 1, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'RECEIPT_PRIORITY', 24, @RateCodeID, 'Priority Receipt', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 3. Inwards pallet unloading: LOADIN_PAL, $3.57 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('LOADIN_PAL', 'Inwards Pallet Unloading', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 3.57, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'LOADIN_PAL', 8, @RateCodeID, 'Inwards Pallet Unloading', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 4. Inwards carton unloading: LOADIN_CTN, $1.45 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('LOADIN_CTN', 'Inwards Carton Unloading', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 1.45, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'LOADIN_CTN', 7, @RateCodeID, 'Inwards Carton Unloading', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 5. Container unloading 20 (L): DEVAN20L999SKU, $445.12 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('DEVAN20L999SKU', 'Container Unloading 20 Loose Drums', 2, 0.00, 445.12, 99999, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'DEVAN20L999SKU', 27, @RateCodeID, 'Container Unloading 20 Loose Drums', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 6. Container unloading 20 (P): DEVAN20P999SKU, $157.76 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('DEVAN20P999SKU', 'Container Unloading 20 Pallet', 2, 0.00, 157.76, 99999, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'DEVAN20P999SKU', 42, @RateCodeID, 'Container Unloading 20 Pallet', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 7. Container unloading 20 (#S) jib: DEVAN20J999SKU, $219.75 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('DEVAN20J999SKU', 'Container Unloading 20 Jib Bulk Bags', 2, 0.00, 219.75, 99999, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'DEVAN20J999SKU', 27, @RateCodeID, 'Container Unloading 20 Jib Bulk Bags', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 8. Container unloading 40 (L): DEVAN40L999SKU, $557.81 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('DEVAN40L999SKU', 'Container Unloading 40 Loose', 2, 0.00, 557.81, 99999, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'DEVAN40L999SKU', 28, @RateCodeID, 'Container Unloading 40 Loose', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 9. Container unloading 40 (P): DEVAN40P999SKU, $332.43 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('DEVAN40P999SKU', 'Container Unloading 40 Pallet', 2, 0.00, 332.43, 99999, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'DEVAN40P999SKU', 42, @RateCodeID, 'Container Unloading 40 Pallet', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 10. Inwards pallet wrapping: WRAPIN_PAL, $4.78 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('WRAPIN_PAL', 'Inwards Pallet Wrapping', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 4.78, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'WRAPIN_PAL', 25, @RateCodeID, 'Inwards Pallet Wrapping', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 11. Put away pallet: PUTAWAY_PAL, $3.57 per unit (TableRate)
--    same rate as LOADIN_PAL: reuse its rate code
SET @RateCodeID = (SELECT RateCodeID FROM dbo.RateCollection WHERE RateCollectionDefnID = @DefnID AND RateChargeCode = 'LOADIN_PAL' AND DeletedFlag = 0);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'PUTAWAY_PAL', 5, @RateCodeID, 'Putaway Pallet', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 12. Put away carton: PUTAWAY_CTN, $0.97 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('PUTAWAY_CTN', 'Putaway Carton', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 0.97, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'PUTAWAY_CTN', 4, @RateCodeID, 'Putaway Carton', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 13. Pallet issue fee: PAL_ISSUE, $1.82 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('PAL_ISSUE', 'Pallet Issue', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 1.82, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'PAL_ISSUE', 30, @RateCodeID, 'Pallet Issue', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 14. Container lift charge (+ fuel levy): CONLIFT, $50.71 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('CONLIFT', 'Container Lift', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 1);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 50.71, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'CONLIFT', 29, @RateCodeID, 'Container Lift', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 15. Storage per pallet (dry): STG_PAL_120_120_180, $4.59 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('STG_PAL_120_120_180', 'Storage 1.2 x 1.2 x 1.8 Dry <1000Kg', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 4.59, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'STG_PAL_120_120_180', 31, @RateCodeID, 'Storage 1.2 x 1.2 x 1.8 Dry <1000Kg', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 16. Storage per pallet (TC): STG_PAL_TC_120_180, $6.22 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('STG_PAL_TC_120_180', 'Storage TC 1.2 x 1.2 x 1.8 <1000Kg', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 6.22, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'STG_PAL_TC_120_180', 31, @RateCodeID, 'Storage TC 1.2 x 1.2 x 1.8 <1000Kg', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 17. Storage per pallet (DG): STG_PAL_DG_120_180, $5.65 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('STG_PAL_DG_120_180', 'Storage DG 1.2 x 1.2 x 1.8 <1000Kg', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 5.65, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'STG_PAL_DG_120_180', 31, @RateCodeID, 'Storage DG 1.2 x 1.2 x 1.8 <1000Kg', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 18. Pallet hire: PALHIRE_CHEPLOS, $1.23 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('PALHIRE_CHEPLOS', 'Pallet Hire Chep/Loscam', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 1.23, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'PALHIRE_CHEPLOS', 32, @RateCodeID, 'Pallet Hire Chep/Loscam', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 19. Pallet hire (plastic): PALHIRE_PLASTIC, $3.42 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('PALHIRE_PLASTIC', 'Pallet Hire Plastic', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 3.42, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'PALHIRE_PLASTIC', 57, @RateCodeID, 'Pallet Hire Plastic', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 20. Order processing fee: ORDER_MAN, $9.63 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('ORDER_MAN', 'Manual Order', 2, 0.00, 9.63, 1, 0.00, 0.00, 1, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'ORDER_MAN', 20, @RateCodeID, 'Manual Order', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 21. EDI order processing fee: ORDER_EDI, $4.78 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('ORDER_EDI', 'EDI Order', 2, 0.00, 4.78, 1, 0.00, 0.00, 1, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'ORDER_EDI', 19, @RateCodeID, 'EDI Order', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 22. Priority order fee: ORDER_PRIORITY, $28.18 flat (Basic)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('ORDER_PRIORITY', 'Priority Order', 2, 0.00, 28.18, 1, 0.00, 0.00, 1, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'ORDER_PRIORITY', 21, @RateCodeID, 'Priority Order', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 23. Full pallet pick: PICK_PAL, $3.57 per unit (TableRate)
--    same rate as LOADIN_PAL: reuse its rate code
SET @RateCodeID = (SELECT RateCodeID FROM dbo.RateCollection WHERE RateCollectionDefnID = @DefnID AND RateChargeCode = 'LOADIN_PAL' AND DeletedFlag = 0);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'PICK_PAL', 2, @RateCodeID, 'Full Pallet Pick', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 24. Inner/unit pick: PICK_CTN, $0.97 per unit (TableRate)
--    same rate as PUTAWAY_CTN: reuse its rate code
SET @RateCodeID = (SELECT RateCodeID FROM dbo.RateCollection WHERE RateCollectionDefnID = @DefnID AND RateChargeCode = 'PUTAWAY_CTN' AND DeletedFlag = 0);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'PICK_CTN', 1, @RateCodeID, 'Carton Pick', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 25. Outwards pallet wrapping: WRAPOUT_PAL, $4.78 per unit (TableRate)
--    same rate as WRAPIN_PAL: reuse its rate code
SET @RateCodeID = (SELECT RateCodeID FROM dbo.RateCollection WHERE RateCollectionDefnID = @DefnID AND RateChargeCode = 'WRAPIN_PAL' AND DeletedFlag = 0);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'WRAPOUT_PAL', 26, @RateCodeID, 'Outwards Pallet Wrapping', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 26. Outwards labeling: LABELOUT, $0.42 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('LABELOUT', 'Outwards Labelling', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 0.42, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'LABELOUT', 35, @RateCodeID, 'Outwards Labelling', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 27. Truckload pallet: LOADOUT_PAL, $3.57 per unit (TableRate)
--    same rate as LOADIN_PAL: reuse its rate code
SET @RateCodeID = (SELECT RateCodeID FROM dbo.RateCollection WHERE RateCollectionDefnID = @DefnID AND RateChargeCode = 'LOADIN_PAL' AND DeletedFlag = 0);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'LOADOUT_PAL', 14, @RateCodeID, 'Truckload Pallet', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 28. Truckload carton: LOADOUT_CTN, $0.97 per unit (TableRate)
--    same rate as PUTAWAY_CTN: reuse its rate code
SET @RateCodeID = (SELECT RateCodeID FROM dbo.RateCollection WHERE RateCollectionDefnID = @DefnID AND RateChargeCode = 'PUTAWAY_CTN' AND DeletedFlag = 0);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'LOADOUT_CTN', 13, @RateCodeID, 'Truckload Carton', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 29. 3rd party con note preparation: CONNOTE_MAN, $9.08 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('CONNOTE_MAN', '3rd Party Connote', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 9.08, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'CONNOTE_MAN', 36, @RateCodeID, '3rd Party Connote', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 30. Delay pallet charge ($1.21389/wk = /7 per day = 0.17): PAL_DELAY, $0.17 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('PAL_DELAY', 'Delay Pallet', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 0.17, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'PAL_DELAY', 37, @RateCodeID, 'Delay Pallet', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 31. Pallet strapping: STRAPOUT_PAL, $6.70 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('STRAPOUT_PAL', 'Strap out Pallet', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 6.70, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'STRAPOUT_PAL', 51, @RateCodeID, 'Strap out Pallet', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 32. Pallet capping: CAPOUT_PAL, $1.13 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('CAPOUT_PAL', 'Pallet cap Outbound', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 1.13, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'CAPOUT_PAL', 52, @RateCodeID, 'Pallet cap Outbound', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- 33. Plastic pallet purchase (2nd hand): PAL_PLAS_PURCH, $32.76 per unit (TableRate)
INSERT INTO dbo.RateCode (RateCode, Description, RateType, MinimumCharge, Basic, IncludedUnits, NewMinimumCharge, NewBasic, NewIncludedUnits, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange, ApplyFuelLevy)
VALUES ('PAL_PLAS_PURCH', 'Plastic Pallet purchase', 2, 0.00, 0.00, 0, 0.00, 0.00, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL, 0);
SET @RateCodeID = SCOPE_IDENTITY();

INSERT INTO dbo.TableRate (RateID, TableBreak, TableUnits, TableCharge, NewTableCharge, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (@RateCodeID, 9999, 1, 32.76, 0, @Now, 'manual', 0, @Now, 'manual', 0, 0, NULL);

INSERT INTO dbo.RateCollection (CompanyID, RateCollectionDefnID, RateChargeCode, RateFunctionID, RateCodeID, Description, SecondarySort, NewRateCodeID, CreatedDateTime, CreatedMethod, CreatedUserID, LastAmendedDateTime, LastAmendedMethod, LastAmendedUserID, DeletedFlag, DateOfChange)
VALUES (19, @DefnID, 'PAL_PLAS_PURCH', 59, @RateCodeID, 'Plastic Pallet purchase', 1, 0, @Now, 'manual', 1, @Now, 'manual', 1, 0, NULL);

-- DevanLookup: remove Ingredient Solutions' 30-SKU rows (no SKU limit on this rate card)
UPDATE dbo.DevanLookup SET DeletedFlag = 1, LastAmendedDateTime = @Now, LastAmendedMethod = 'manual'
WHERE ID IN (29, 31, 33, 35) AND OwnerID = 19;   -- DEVAN20L30SKU, DEVAN40L30SKU, DEVAN20P30SKU, DEVAN40P30SKU

-- Check
SELECT rc.ID, rc.RateChargeCode, rc.RateFunctionID, r.ID AS RateCodeID, r.Basic, r.IncludedUnits, t.TableCharge
FROM dbo.RateCollection rc
JOIN dbo.RateCode r       ON r.ID = rc.RateCodeID
LEFT JOIN dbo.TableRate t ON t.RateID = r.ID
WHERE rc.RateCollectionDefnID = @DefnID
ORDER BY rc.ID;

ROLLBACK TRANSACTION;   -- change to COMMIT TRANSACTION once the check looks right

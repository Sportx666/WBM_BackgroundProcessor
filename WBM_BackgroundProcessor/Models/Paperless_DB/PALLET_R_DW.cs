using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WBM_BackgroundProcessor.Models.Paperless_DB
{
    public class PALLET_R_DW
    {
        [Key]
        public string KEYID { get; set; }
        [Column("SITE.NO")]
        public string? SITE_NO { get; set; }
        public string? PAL_NO { get; set; }

        public string? PDETAIL_ID { get; set; }

        public decimal? QTY { get; set; }

        public string? TRUCK_NO { get; set; }

        public decimal? NO_CHEPS { get; set; }

        public string? CARTON_MASTER { get; set; }

        public string? PAL_STATUS { get; set; }

        public string? BATCH_NO{ get; set; }

        public DateTime? USE_BY_DATE { get; set; }

        public string? LOT_NO{ get; set; }

        public decimal? CARTON_QTY { get; set; }

        public string? EAN_LABEL{ get; set; }
        public string? PRODUCT_CODE { get; set; }

        public decimal? QTY_BU_1 { get; set; }
        public decimal? QTY_BU_2 { get; set; }

        public decimal? QTY_BU_3 { get; set; }
        public string? PAL_TYPE { get; set; }

        public string? PICKED_PALLET{ get; set; }

        public decimal? LOADED_QTY { get; set; }
        public decimal? CONFIRM_QTY { get; set; }

        public string? PICKED_PALLET_STATUS { get; set; }
        public string? LOAD_NO { get; set; }

        public string? POSITION { get; set; }

        public string? DEST_POSITION { get; set; }

        public decimal? PAL_WEIGHT { get; set; }

        public decimal? PAL_CUBE { get; set; }

        public decimal? NO_SHIPPERS { get; set; }

        public decimal? CARTON_LABEL_CNT { get; set; }

        public decimal? CARTON_LABEL_QTY { get; set; }

        public string? OUTSORT_ZONE { get; set; }

        public string? MD_PALLET_FLAG{ get; set; }

        public string? ORG_POSITION { get; set; }

        public decimal? RC_QTY { get; set; }

        public string? CARTON_SSCC { get; set; }
        public string? TO_DB_SSCC { get; set; }

        public decimal? PALR_SPACE { get; set; }
        public decimal? PAL_HEIGHT { get; set; }
        public decimal? PAL_WIDTH { get; set; }
        public decimal? PAL_DEPTH { get; set; }

        public string? PO_SUPP_INV_NO { get; set; }
        public decimal? PROD_NO { get; set; }
        public DateTime? CREATE_DATE { get; set; }
    }
}

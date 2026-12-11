namespace ApiSalonyar.Models.Corporate
{
    public static class CorpStatus
    {
        // قرارداد
        public const string ContractActive = "ACTIVE";
        public const string ContractCompleted = "COMPLETED";
        public const string ContractExpired = "EXPIRED";
        public const string ContractCancelled = "CANCELLED";

        // نوع آیتم قرارداد
        public const string ItemService = "SERVICE";
        public const string ItemAmount = "AMOUNT";

        // اعتبار خدمت
        public const string ServiceUnused = "UNUSED";
        public const string ServiceUsed = "USED";
        public const string ServiceExpired = "EXPIRED";
        public const string ServiceVoid = "VOID";
        public const string ServiceReserved = "RESERVED";


        // اعتبار مبلغی
        public const string AmountActive = "ACTIVE";
        public const string AmountDepleted = "DEPLETED";
        public const string AmountExpired = "EXPIRED";
        public const string AmountVoid = "VOID";

        // دفتر تراکنش مبلغی
        public const string TxUse = "USE";
        public const string TxRevert = "REVERT";

        // وضعیت اتصال رزرو به اعتبار
        public const string ResCreditPending = "PENDING";
        public const string ResCreditConsumed = "CONSUMED";
        public const string ResCreditCancelled = "CANCELLED";

        // نوع اعتبار در رزرو
        public const string KindService = "SERVICE";
        public const string KindAmount = "AMOUNT";
    }
}
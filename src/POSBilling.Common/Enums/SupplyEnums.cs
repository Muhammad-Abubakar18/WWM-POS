namespace POSBilling.Common.Enums;

public enum SupplyType
{
    Import = 1,
    Export = 2
}

public enum PaymentStatus
{
    Pending = 1,
    Partial = 2,
    Paid = 3,
    Overpaid = 4
}

public enum ShipmentStatus
{
    Pending = 1,
    Shipped = 2,
    InTransit = 3,
    CustomsHold = 4,
    Received = 5,
    Delivered = 6,
    Cancelled = 7
}

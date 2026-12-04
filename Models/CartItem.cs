namespace LaGilap.Models
{
    public class CartItem
    {
        public int ProductId { get; set; }
        public int StallId { get; set; }
        public string StallName { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public decimal Subtotal => Price * Quantity;
    }
}
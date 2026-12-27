namespace PearlTide.Life
{
    // This currency belongs to the travel passport, never to a construction document.
    internal static class PassportPayments
    {
        internal const int Stay = 250, Reef = 250, NewCultivar = 450, Survey = 120;
        internal const int FirstDive = 150, Welcome = 180, Wish = 350;

        internal static void Credit(Passport book, long amount)
        {
            if (amount < 0) throw new System.ArgumentOutOfRangeException(nameof(amount));
            book.coins = checked(book.coins + amount);
        }

        internal static void Purchase(Passport book, int price)
        {
            if (price < 0 || book.coins < price) throw new System.InvalidOperationException("余额不足");
            book.coins -= price;
        }
    }
}

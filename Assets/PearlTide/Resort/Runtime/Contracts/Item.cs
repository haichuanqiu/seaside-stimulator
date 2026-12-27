namespace PearlResort
{
    // Serialized identifiers. Append new values without renumbering existing saves.
    public enum Kind { Home, Pier, Lobby, Room, Shade, Chair, Flower, Shell, Palm, Counter, Marble, Table, Dining, Rattan, Stool, Candle, Dinner, Bed, BlueBed, Lantern, Counter2, Counter3, LowTable, TallTable, Cushion, LoungeSofa, LoungeRecliner, LoungeTable, DeskChair, DeskScreen, Boardwalk }
    public enum Form { Mixed, Stag, Table, Brain, Leaf, Bush, Elk, Terrace, Bouquet, Crown, Forest, Layers, Rose, Mass }
    public enum Item { Empty, Brush, Rod, Can, Tongs, Rack, Rock, Shell, Fish, Seed, Coconut, Watch, Branch=12, Young=36, Reef=60, Kayak=60+15*((int)Form.Mass+1), End }
}

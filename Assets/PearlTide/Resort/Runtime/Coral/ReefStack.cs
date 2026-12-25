using UnityEngine;

namespace PearlResort
{
    // 14 forms per non-empty set of pigments. Order and duplicate pigments do not matter.
    public static class ReefStack
    {
        public const int Forms=(int)Form.Mass+1;
        public static int Mask(Reef reef)
        {
            int mask=0;
            foreach(int sample in reef.stock)mask|=1<<(sample%4);
            return Mathf.Max(1,mask);
        }
        public static Item Key(Reef reef)=>Item.Reef+(Mask(reef)-1)*Forms+(int)reef.form;
        public static int Colors(Item key)=>1+((int)key-(int)Item.Reef)/Forms;
        public static int Shape(Item key)=>((int)key-(int)Item.Reef)%Forms;
        static readonly Sprite[] sprites=new Sprite[Forms*15];
        static Texture2D atlas;
        public static Sprite Icon(Item key)
        {
            int index=(int)key-(int)Item.Reef;
            if(sprites[index])return sprites[index];
            if(!atlas)atlas=Resources.Load<Texture2D>("PearlResort/ReefStacks");
            if(!atlas)return null;
            int size=atlas.width/Forms;
            return sprites[index]=Sprite.Create(atlas,new Rect(Shape(key)*size,(Colors(key)-1)*size,size,size),
                new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        }
    }
}

namespace GPT_Core.management.personnel
{
    public class Country(string code, string name)
    {
        public string Code { get; } = code;
        public string Name { get; } = name;

        public override string ToString()
            => $"{Name} ({Code})";
    }
}

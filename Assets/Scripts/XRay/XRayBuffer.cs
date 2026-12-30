using UnityEngine;

// A list of values for XRayShader that is sent to the graphics card every frame. It grows when it has to.
public class XRayBuffer
{
    public Vector4[] Values { get; private set; }

    private readonly Material material;
    private readonly int property;
    private GraphicsBuffer buffer;

    public XRayBuffer(Material material, string property, int size)
    {
        this.material = material;
        this.property = Shader.PropertyToID(property);
        Values = new Vector4[size];
    }

    // Everything has to be written again afterwards
    public void MakeRoom(int count)
    {
        if (count > Values.Length) Values = new Vector4[Mathf.NextPowerOfTwo(count)];
    }

    public void Upload(int count)
    {
        if (buffer == null || buffer.count < Values.Length)
        {
            buffer?.Release();
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Values.Length, 16);
            material.SetBuffer(property, buffer);
        }
        buffer.SetData(Values, 0, 0, count);
    }

    public void Dispose() => buffer?.Release();
}

using UnityEngine;

// Geometry shared by the skier, course furniture and landmarks.
public static class AlpineArt
{
    public static readonly Color Ink = new Color(.12f,.21f,.29f), Amber = new Color(1,.65f,.15f),
        Red = new Color(.94f,.23f,.15f), Teal = new Color(.03f,.54f,.55f), Snow = new Color(.95f,.98f,1);

    public static void Beam(this SnowMesh m, Vector3 a, Vector3 b, float r, float end, Color c, int sides=8)
    {
        Vector3 axis=(b-a).normalized;
        Vector3 u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
        Vector3 v=Vector3.Cross(axis,u);
        for(int i=0;i<sides;i++)
        {
            float t=i*2*Mathf.PI/sides, s=(i+1)*2*Mathf.PI/sides;
            Vector3 p=u*Mathf.Cos(t)+v*Mathf.Sin(t), q=u*Mathf.Cos(s)+v*Mathf.Sin(s);
            m.Quad(a+p*r,a+q*r,b+q*end,b+p*end,c);
            m.Tri(b,b+p*end,b+q*end,c);
            m.Tri(a,a+q*r,a+p*r,c);
        }
    }

    public static void Oval(this SnowMesh m,Vector3 center,Vector3 size,Color c)
    {
        const int n=12, bands=7;
        for(int j=0;j<bands;j++)
        for(int i=0;i<n;i++)
        {
            Vector3 P(int k,int h)
            {
                float a=k*Mathf.PI*2/n,b=h*Mathf.PI/bands-Mathf.PI*.5f;
                return center+Vector3.Scale(size,new Vector3(Mathf.Cos(b)*Mathf.Cos(a),Mathf.Sin(b),Mathf.Cos(b)*Mathf.Sin(a)));
            }
            m.Quad(P(i,j),P(i,j+1),P(i+1,j+1),P(i+1,j),c);
        }
    }

    public static Transform Skier(Material mat,Transform parent)
    {
        return AlpineModels.Place("Racer",mat,parent,Vector3.zero);
    }
}

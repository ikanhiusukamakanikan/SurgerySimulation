"""Raster coverage check for actual mesh UV triangles (no polygon fan guess)."""
import numpy as np

def check_triangles(triangles, resolution=512):
    triangles = np.asarray(triangles, dtype=np.float64)
    assert triangles.ndim == 3 and triangles.shape[1:] == (3,2)
    assert np.isfinite(triangles).all()
    assert triangles.min() >= -1e-5 and triangles.max() <= 1.00001
    coverage = np.zeros((resolution,resolution),dtype=np.uint16)
    areas, degenerate = 0.0, 0
    for tri in triangles:
        a,b,c=tri
        cross=(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
        area=abs(cross)*0.5
        areas += area
        if area < 1e-13:
            degenerate += 1
            continue
        tri=tri*resolution
        lower=np.maximum(np.floor(tri.min(axis=0)-0.5).astype(int),0)
        upper=np.minimum(np.ceil(tri.max(axis=0)-0.5).astype(int)+1,resolution)
        if np.any(upper<=lower): continue
        x,y=np.meshgrid(np.arange(lower[0],upper[0])+0.5,np.arange(lower[1],upper[1])+0.5)
        a,b,c=tri
        denominator=(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
        u=((x-a[0])*(c[1]-a[1])-(y-a[1])*(c[0]-a[0]))/denominator
        v=((b[0]-a[0])*(y-a[1])-(b[1]-a[1])*(x-a[0]))/denominator
        inside=(u>1e-6)&(v>1e-6)&(u+v<1-1e-6)
        coverage[lower[1]:upper[1],lower[0]:upper[0]]+=inside.astype(np.uint16)
    covered=int(np.count_nonzero(coverage))
    overlaps=int(np.count_nonzero(coverage>1))
    return {'resolution':resolution,'covered_samples':covered,
            'overlapping_samples':overlaps,'overlap_fraction':overlaps/max(covered,1),
            'uv_area':float(areas),'degenerate_triangles':degenerate}

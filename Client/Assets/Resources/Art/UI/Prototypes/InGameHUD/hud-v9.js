'use strict';
// Pixel positions measured in Unity Play Mode, develop bfd56c7b, 2560x1440.
// CanvasPainter.BeginEditing owns the real camera/cursor; this is only its visual prototype.
const oldSurfaceCorners=surfaceCorners.map(p=>p.slice());
const fixedSurfaceCorners=[[.315618,.076271],[.684382,.076271],[.684382,.923729],[.315618,.923729]];
const baseSetScene=setScene;
function applyFixedCameraLayout(){
  const drawing=state.scene==='draw';
  surfaceCorners.splice(0,4,...(drawing?fixedSurfaceCorners:oldSurfaceCorners).map(p=>p.slice()));
  if(drawing)document.querySelector('.world').style.backgroundImage="url('unity-v9-fixed-camera-clean.png')";
  fitSurface();
  $('preview-note').textContent='v9 · develop bfd56c7b · 고정 카메라 실측 · 그리기 중 중앙 화판 비우기 / HTML 동작 예시';
}
setScene=function(scene){baseSetScene(scene);applyFixedCameraLayout()};
const fixedHint=document.createElement('p');fixedHint.className='fixed-view-hint';fixedHint.textContent='시점 고정 · 낮/밤 같은 화구';document.querySelector('.top-stack').append(fixedHint);
document.querySelector('.preview-controls>span').textContent='SSketch · Unity 에셋 v9';
const assetLink=document.createElement('a');assetLink.href='unity-assets-gallery.html';assetLink.textContent='Unity 에셋 화면 보기';assetLink.style.cssText='color:#fff2d3;padding:7px';document.querySelector('.test-options').append(assetLink);
applyFixedCameraLayout();
